using Deutschtrainer.Domain.Grammar;

namespace Deutschtrainer.Domain.Skills;

public enum SkillType { Conj, CaseArt, AdjEnd, PrepCase, WordRuDe, WordDeRu, WordGender, WordContext }

public static class SkillTypeCodes
{
    private static readonly string[] Codes =
        ["CONJ", "CASE_ART", "ADJ_END", "PREP_CASE", "WORD_RU_DE", "WORD_DE_RU", "WORD_GENDER", "WORD_CONTEXT"];

    public static string Code(this SkillType type) => Codes[(int)type];

    public static bool IsGrammar(this SkillType type) => type <= SkillType.PrepCase;

    public static SkillType Parse(string code)
    {
        var index = Array.IndexOf(Codes, code);
        return index >= 0 ? (SkillType)index : throw new FormatException($"Unknown skill type '{code}'.");
    }
}

/// <summary>
/// A skill id such as <c>CONJ#koennen#ich#PRAET</c>: the type code, then '#'-separated ASCII parts.
/// It is the <c>&lt;type&gt;#&lt;ref&gt;</c> part of the DynamoDB sort key <c>SKILL#&lt;type&gt;#&lt;ref&gt;</c> (SPEC §4.2).
/// </summary>
public readonly record struct SkillId
{
    private SkillId(string value, SkillType type)
    {
        Value = value;
        Type = type;
    }

    public string Value { get; }

    public SkillType Type { get; }

    public static SkillId Conj(string verbKey, Person person, Tense tense) =>
        new($"CONJ#{verbKey}#{person.Code()}#{tense.Code()}", SkillType.Conj);

    public static SkillId CaseArt(GrammaticalCase @case, Gender gender, ArticleKind kind) =>
        new($"CASE_ART#{@case.Code()}#{gender.Code()}#{kind.Code()}", SkillType.CaseArt);

    public static SkillId AdjEnd(GrammaticalCase @case, Gender gender, Declension declension) =>
        new($"ADJ_END#{@case.Code()}#{gender.Code()}#{declension.Code()}", SkillType.AdjEnd);

    public static SkillId PrepCase(string prepositionKey, PrepositionUse use) =>
        new(use == PrepositionUse.Fixed ? $"PREP_CASE#{prepositionKey}" : $"PREP_CASE#{prepositionKey}#{use.Code()}", SkillType.PrepCase);

    /// <summary>Parses any skill id; the parts after the type are not validated against the tables.</summary>
    public static SkillId Parse(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var separator = value.IndexOf('#', StringComparison.Ordinal);
        if (separator <= 0 || separator == value.Length - 1)
        {
            throw new FormatException($"Invalid skill id '{value}'.");
        }

        return new SkillId(value, SkillTypeCodes.Parse(value[..separator]));
    }

    public static bool TryParse(string? value, out SkillId id)
    {
        try
        {
            id = Parse(value!);
            return true;
        }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            id = default;
            return false;
        }
    }

    /// <summary>The parts after the type code.</summary>
    public string[] Parts => Value.Split('#')[1..];

    public override string ToString() => Value;
}
