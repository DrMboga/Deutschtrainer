using System.Collections.Frozen;
using Deutschtrainer.Domain.Grammar;

namespace Deutschtrainer.Domain.Skills;

/// <summary>A grammar skill with its single correct answer, taken from the static tables.</summary>
/// <param name="Id">The skill id.</param>
/// <param name="Expected">The answer exactly as it should be typed.</param>
/// <param name="Cue">What to produce, in German, e.g. "können · ich · Präteritum".</param>
public sealed record GrammarSkill(SkillId Id, string Expected, string Cue);

/// <summary>Every grammar skill that the static tables define.</summary>
public sealed class SkillCatalog
{
    private readonly FrozenDictionary<string, GrammarSkill> _byId;

    public SkillCatalog(GrammarTables tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        All = [.. Conjugation(tables), .. CaseArticles(tables), .. AdjectiveEndings(tables), .. Prepositions(tables)];
        _byId = All.ToFrozenDictionary(s => s.Id.Value);
    }

    public static SkillCatalog Current { get; } = new(GrammarTables.Current);

    public IReadOnlyList<GrammarSkill> All { get; }

    /// <summary>
    /// The skills seeded for review. Phase 1 seeds only CONJ: case skills wait for generated exercises
    /// (Phase 4), because template sentences for them would need nouns and context (SPEC §10).
    /// </summary>
    public IEnumerable<GrammarSkill> Seedable => All.Where(s => s.Id.Type == SkillType.Conj);

    public GrammarSkill? Find(SkillId id) => _byId.GetValueOrDefault(id.Value);

    private static IEnumerable<GrammarSkill> Conjugation(GrammarTables tables) =>
        from verb in tables.Verbs
        from tense in verb.Tenses
        from person in Enum.GetValues<Person>()
        select new GrammarSkill(
            SkillId.Conj(verb.Key, person, tense),
            verb.Forms[(tense, person)],
            $"{verb.Infinitive} · {PersonLabel(person)} · {tense.GermanName()}");

    private static IEnumerable<GrammarSkill> CaseArticles(GrammarTables tables) =>
        tables.Articles
            .OrderBy(a => a.Kind).ThenBy(a => a.Case).ThenBy(a => a.Gender)
            .Select(a => new GrammarSkill(
                SkillId.CaseArt(a.Case, a.Gender, a.Kind),
                a.Article,
                $"{CaseName(a.Case)} · {GenderName(a.Gender)} · {ArticleName(a.Kind)}"));

    private static IEnumerable<GrammarSkill> AdjectiveEndings(GrammarTables tables) =>
        tables.AdjectiveEndings
            .OrderBy(e => e.Declension).ThenBy(e => e.Case).ThenBy(e => e.Gender)
            .Select(e => new GrammarSkill(
                SkillId.AdjEnd(e.Case, e.Gender, e.Declension),
                e.Ending,
                $"{CaseName(e.Case)} · {GenderName(e.Gender)} · {DeclensionName(e.Declension)}"));

    private static IEnumerable<GrammarSkill> Prepositions(GrammarTables tables) =>
        tables.Prepositions.Select(p => new GrammarSkill(
            SkillId.PrepCase(p.Key, p.Use),
            p.Case.Code(),
            p.Use switch
            {
                PrepositionUse.Motion => $"{p.Word} (wohin?)",
                PrepositionUse.Location => $"{p.Word} (wo?)",
                _ => p.Word,
            }));

    internal static string PersonLabel(Person p) => p switch
    {
        Person.Er => "er/sie/es",
        Person.Sie => "sie/Sie",
        _ => p.Code(),
    };

    internal static string CaseName(GrammaticalCase c) => c switch
    {
        GrammaticalCase.Nom => "Nominativ",
        GrammaticalCase.Akk => "Akkusativ",
        GrammaticalCase.Dat => "Dativ",
        _ => "Genitiv",
    };

    private static string GenderName(Gender g) => g switch
    {
        Gender.M => "maskulin",
        Gender.F => "feminin",
        Gender.N => "neutral",
        _ => "Plural",
    };

    private static string ArticleName(ArticleKind k) => k switch
    {
        ArticleKind.Definite => "bestimmter Artikel",
        ArticleKind.Indefinite => "unbestimmter Artikel",
        _ => "kein",
    };

    private static string DeclensionName(Declension d) => d switch
    {
        Declension.Weak => "nach der/die/das",
        Declension.Mixed => "nach ein/kein",
        _ => "ohne Artikel",
    };
}
