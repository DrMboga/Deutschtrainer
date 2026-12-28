namespace Deutschtrainer.Domain.Grammar;

/// <summary>Grammatical person; <see cref="Er"/> covers er/sie/es, <see cref="Sie"/> covers sie (plural) and Sie.</summary>
public enum Person { Ich, Du, Er, Wir, Ihr, Sie }

public enum Tense { Praesens, Praeteritum }

public enum GrammaticalCase { Nom, Akk, Dat, Gen }

/// <summary>Gender in the singular, or plural (which has no gender in German).</summary>
public enum Gender { M, F, N, Pl }

/// <summary>der/die/das, ein/eine, kein/keine.</summary>
public enum ArticleKind { Definite, Indefinite, Negative }

/// <summary>Adjective declension: weak after der-words, mixed after ein-words, strong without an article.</summary>
public enum Declension { Weak, Mixed, Strong }

/// <summary>How a preposition picks its case: always the same, or (two-way prepositions) by motion or location.</summary>
public enum PrepositionUse { Fixed, Motion, Location }

/// <summary>The stable codes used in JSON resources and skill ids. Never rename: they are stored in DynamoDB.</summary>
public static class GrammarCodes
{
    public static string Code(this Person p) => p switch
    {
        Person.Ich => "ich", Person.Du => "du", Person.Er => "er",
        Person.Wir => "wir", Person.Ihr => "ihr", Person.Sie => "sie",
        _ => throw new ArgumentOutOfRangeException(nameof(p), p, null),
    };

    public static string Code(this Tense t) => t switch
    {
        Tense.Praesens => "PRAES", Tense.Praeteritum => "PRAET",
        _ => throw new ArgumentOutOfRangeException(nameof(t), t, null),
    };

    public static string Code(this GrammaticalCase c) => c switch
    {
        GrammaticalCase.Nom => "NOM", GrammaticalCase.Akk => "AKK", GrammaticalCase.Dat => "DAT", GrammaticalCase.Gen => "GEN",
        _ => throw new ArgumentOutOfRangeException(nameof(c), c, null),
    };

    public static string Code(this Gender g) => g switch
    {
        Gender.M => "M", Gender.F => "F", Gender.N => "N", Gender.Pl => "PL",
        _ => throw new ArgumentOutOfRangeException(nameof(g), g, null),
    };

    public static string Code(this ArticleKind k) => k switch
    {
        ArticleKind.Definite => "DEF", ArticleKind.Indefinite => "INDEF", ArticleKind.Negative => "NEG",
        _ => throw new ArgumentOutOfRangeException(nameof(k), k, null),
    };

    public static string Code(this Declension d) => d switch
    {
        Declension.Weak => "WEAK", Declension.Mixed => "MIXED", Declension.Strong => "STRONG",
        _ => throw new ArgumentOutOfRangeException(nameof(d), d, null),
    };

    public static string Code(this PrepositionUse u) => u switch
    {
        PrepositionUse.Fixed => "FIXED", PrepositionUse.Motion => "MOTION", PrepositionUse.Location => "LOCATION",
        _ => throw new ArgumentOutOfRangeException(nameof(u), u, null),
    };

    /// <summary>German display name of a tense.</summary>
    public static string GermanName(this Tense t) => t == Tense.Praesens ? "Präsens" : "Präteritum";

    public static T Parse<T>(string code) where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
        {
            if (CodeOf(value) == code)
            {
                return value;
            }
        }

        throw new FormatException($"Unknown {typeof(T).Name} code '{code}'.");
    }

    private static string CodeOf<T>(T value) where T : struct, Enum => value switch
    {
        Person p => p.Code(),
        Tense t => t.Code(),
        GrammaticalCase c => c.Code(),
        Gender g => g.Code(),
        ArticleKind k => k.Code(),
        Declension d => d.Code(),
        PrepositionUse u => u.Code(),
        _ => throw new NotSupportedException(typeof(T).Name),
    };
}
