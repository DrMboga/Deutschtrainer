using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Deutschtrainer.Domain.Grammar;

/// <summary>A verb with its conjugation table. <see cref="Kind"/> picks the template sentence shape.</summary>
public sealed record Verb(string Key, string Infinitive, string Kind, FrozenDictionary<(Tense, Person), string> Forms)
{
    public IEnumerable<Tense> Tenses => Forms.Keys.Select(k => k.Item1).Distinct().Order();
}

public sealed record Preposition(string Key, string Word, PrepositionUse Use, GrammaticalCase Case);

/// <summary>
/// The static grammar tables (ADR-0008), loaded once from the JSON resources embedded in this assembly.
/// Every lookup is deterministic; nothing here ever calls an LLM.
/// </summary>
public sealed class GrammarTables
{
    private static readonly Lazy<GrammarTables> Lazy = new(Load);

    private readonly FrozenDictionary<(ArticleKind, GrammaticalCase, Gender), string> _articles;
    private readonly FrozenDictionary<(Declension, GrammaticalCase, Gender), string> _endings;

    private GrammarTables(
        IReadOnlyList<Verb> verbs,
        FrozenDictionary<(ArticleKind, GrammaticalCase, Gender), string> articles,
        FrozenDictionary<(Declension, GrammaticalCase, Gender), string> endings,
        IReadOnlyList<Preposition> prepositions,
        int version)
    {
        Verbs = verbs;
        _articles = articles;
        _endings = endings;
        Prepositions = prepositions;
        Version = version;
    }

    public static GrammarTables Current => Lazy.Value;

    /// <summary>Sum of the resource versions; recorded with review logs so later table fixes stay traceable.</summary>
    public int Version { get; }

    public IReadOnlyList<Verb> Verbs { get; }

    public IReadOnlyList<Preposition> Prepositions { get; }

    public IEnumerable<(ArticleKind Kind, GrammaticalCase Case, Gender Gender, string Article)> Articles =>
        _articles.Select(a => (a.Key.Item1, a.Key.Item2, a.Key.Item3, a.Value));

    public IEnumerable<(Declension Declension, GrammaticalCase Case, Gender Gender, string Ending)> AdjectiveEndings =>
        _endings.Select(e => (e.Key.Item1, e.Key.Item2, e.Key.Item3, e.Value));

    public Verb Verb(string key) =>
        Verbs.FirstOrDefault(v => v.Key == key) ?? throw new KeyNotFoundException($"Unknown verb '{key}'.");

    /// <summary>The conjugated form, or <see langword="null"/> if the verb has no such tense (möchten has no Präteritum).</summary>
    public string? Conjugate(string verbKey, Tense tense, Person person) =>
        Verb(verbKey).Forms.GetValueOrDefault((tense, person));

    /// <summary>The article, or <see langword="null"/> where none exists (plural indefinite).</summary>
    public string? Article(ArticleKind kind, GrammaticalCase @case, Gender gender) =>
        _articles.GetValueOrDefault((kind, @case, gender));

    public string AdjectiveEnding(Declension declension, GrammaticalCase @case, Gender gender) =>
        _endings[(declension, @case, gender)];

    internal static T ReadResource<T>(string name, JsonTypeInfo<T> typeInfo)
    {
        var resource = $"Deutschtrainer.Domain.Resources.{name}";
        using var stream = typeof(GrammarTables).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Embedded resource '{resource}' not found.");
        return JsonSerializer.Deserialize(stream, typeInfo)
            ?? throw new InvalidOperationException($"Embedded resource '{resource}' is empty.");
    }

    private static readonly Gender[] CellOrder = [Gender.M, Gender.F, Gender.N, Gender.Pl];

    private static GrammarTables Load()
    {
        var ctx = GrammarJsonContext.Default;
        var conj = ReadResource("conjugations.json", ctx.ConjugationsJson);
        var art = ReadResource("articles.json", ctx.ArticlesJson);
        var adj = ReadResource("adjective-endings.json", ctx.AdjectiveEndingsJson);
        var prep = ReadResource("prepositions.json", ctx.PrepositionsJson);

        var persons = conj.Persons.Select(GrammarCodes.Parse<Person>).ToArray();
        if (!persons.SequenceEqual(Enum.GetValues<Person>()))
        {
            throw new InvalidOperationException("conjugations.json: persons must be ich, du, er, wir, ihr, sie.");
        }

        var verbs = conj.Verbs.Select(v =>
        {
            var forms = new Dictionary<(Tense, Person), string>();
            AddTense(v, Tense.Praesens, v.Praesens, forms);
            AddTense(v, Tense.Praeteritum, v.Praeteritum, forms);
            if (forms.Count == 0)
            {
                throw new InvalidOperationException($"conjugations.json: verb '{v.Key}' has no forms.");
            }

            return new Verb(v.Key, v.Infinitive, v.Kind, forms.ToFrozenDictionary());
        }).ToArray();

        var articles = new Dictionary<(ArticleKind, GrammaticalCase, Gender), string>();
        foreach (var (kind, cases) in art.Articles)
        {
            foreach (var (@case, cells) in Cells(cases, "articles.json"))
            {
                for (var i = 0; i < cells.Length; i++)
                {
                    if (cells[i] is { } article)
                    {
                        articles[(GrammarCodes.Parse<ArticleKind>(kind), @case, CellOrder[i])] = article;
                    }
                }
            }
        }

        var endings = new Dictionary<(Declension, GrammaticalCase, Gender), string>();
        foreach (var (declension, cases) in adj.Endings)
        {
            foreach (var (@case, cells) in Cells(cases, "adjective-endings.json"))
            {
                for (var i = 0; i < cells.Length; i++)
                {
                    endings[(GrammarCodes.Parse<Declension>(declension), @case, CellOrder[i])] =
                        cells[i] ?? throw new InvalidOperationException("adjective-endings.json: every cell needs an ending.");
                }
            }
        }

        var prepositions = prep.Fixed
            .Select(p => new Preposition(p.Key, p.Word ?? p.Key, PrepositionUse.Fixed,
                GrammarCodes.Parse<GrammaticalCase>(p.Case ?? throw new InvalidOperationException($"prepositions.json: '{p.Key}' needs a case."))))
            .Concat(prep.TwoWay.SelectMany(p => new[]
            {
                new Preposition(p.Key, p.Word ?? p.Key, PrepositionUse.Motion, GrammaticalCase.Akk),
                new Preposition(p.Key, p.Word ?? p.Key, PrepositionUse.Location, GrammaticalCase.Dat),
            }))
            .ToArray();

        return new GrammarTables(verbs, articles.ToFrozenDictionary(), endings.ToFrozenDictionary(), prepositions,
            conj.Version + art.Version + adj.Version + prep.Version);
    }

    private static void AddTense(VerbJson verb, Tense tense, string[]? forms, Dictionary<(Tense, Person), string> into)
    {
        if (forms is null)
        {
            return;
        }

        if (forms.Length != 6 || forms.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException($"conjugations.json: {verb.Key} {tense.Code()} needs 6 forms.");
        }

        for (var i = 0; i < 6; i++)
        {
            into[(tense, (Person)i)] = forms[i];
        }
    }

    private static IEnumerable<(GrammaticalCase Case, string?[] Cells)> Cells<TCell>(
        Dictionary<string, TCell[]> cases, string file)
    {
        if (cases.Count != 4)
        {
            throw new InvalidOperationException($"{file}: every table needs NOM, AKK, DAT and GEN.");
        }

        foreach (var (code, cells) in cases)
        {
            if (cells.Length != 4)
            {
                throw new InvalidOperationException($"{file}: {code} needs 4 cells (M, F, N, PL).");
            }

            yield return (GrammarCodes.Parse<GrammaticalCase>(code), cells.Select(c => c as string).ToArray());
        }
    }
}
