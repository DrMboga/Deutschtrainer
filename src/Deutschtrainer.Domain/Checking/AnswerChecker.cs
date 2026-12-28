using System.Globalization;
using System.Text;
using Deutschtrainer.Domain.Grammar;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Domain.Checking;

public enum Verdict
{
    Wrong,

    /// <summary>Right word, imperfect spelling: wrong capitalisation, ae/oe/ue for ä/ö/ü, or ss for ß (SPEC §2.3).</summary>
    Tolerated,

    Correct,
}

public sealed record AnswerCheck(Verdict Verdict, string Expected, string Given)
{
    public bool IsCorrect => Verdict != Verdict.Wrong;
}

/// <summary>Deterministic checking of grammar answers against the static tables (ADR-0008). No LLM involved.</summary>
public static class AnswerChecker
{
    public static AnswerCheck Check(GrammarSkill skill, string? answer)
    {
        ArgumentNullException.ThrowIfNull(skill);
        var given = Normalise(answer);

        return skill.Id.Type switch
        {
            SkillType.PrepCase => new AnswerCheck(CheckCase(skill.Expected, given), skill.Expected, given),
            SkillType.AdjEnd => new AnswerCheck(CheckText(skill.Expected, given.TrimStart('-')), skill.Expected, given),
            _ => new AnswerCheck(CheckText(skill.Expected, given), skill.Expected, given),
        };
    }

    /// <summary>Compares a free-text answer with the expected form.</summary>
    public static Verdict CheckText(string expected, string given)
    {
        ArgumentNullException.ThrowIfNull(expected);
        given = Normalise(given);
        if (given.Length == 0)
        {
            return Verdict.Wrong;
        }

        if (string.Equals(expected, given, StringComparison.Ordinal))
        {
            return Verdict.Correct;
        }

        return string.Equals(Fold(expected), Fold(given), StringComparison.Ordinal) ? Verdict.Tolerated : Verdict.Wrong;
    }

    /// <summary>
    /// Trims, collapses inner whitespace and composes decomposed umlauts (a + U+0308 → ä), as some keyboards send them.
    /// Done by hand: with InvariantGlobalization (Directory.Build.props, also on Lambda) string.Normalize leaves
    /// non-ASCII text unchanged.
    /// </summary>
    public static string Normalise(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var parts = ComposeUmlauts(text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts);
    }

    private const char CombiningDiaeresis = '\u0308';

    private static string ComposeUmlauts(string text)
    {
        if (!text.Contains(CombiningDiaeresis, StringComparison.Ordinal))
        {
            return text;
        }

        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c == CombiningDiaeresis && sb.Length > 0)
            {
                var composed = sb[^1] switch
                {
                    'a' => 'ä', 'o' => 'ö', 'u' => 'ü', 'A' => 'Ä', 'O' => 'Ö', 'U' => 'Ü',
                    _ => '\0',
                };
                if (composed != '\0')
                {
                    sb[^1] = composed;
                    continue;
                }
            }

            sb.Append(c);
        }

        return sb.ToString();
    }

    /// <summary>Lower case with umlauts and ß spelled out, so tolerated variants compare equal.</summary>
    internal static string Fold(string text) =>
        text.ToLower(CultureInfo.InvariantCulture)
            .Replace("ä", "ae", StringComparison.Ordinal)
            .Replace("ö", "oe", StringComparison.Ordinal)
            .Replace("ü", "ue", StringComparison.Ordinal)
            .Replace("ß", "ss", StringComparison.Ordinal);

    /// <summary>Case names are labels, not spelling: "DAT", "dat", "Dativ" and "D" all count as correct.</summary>
    private static Verdict CheckCase(string expectedCode, string given)
    {
        var answer = Fold(given).TrimEnd('.');
        var expected = GrammarCodes.Parse<GrammaticalCase>(expectedCode);
        string[] accepted =
        [
            Fold(expected.Code()),
            Fold(SkillCatalog.CaseName(expected)),
            Fold(SkillCatalog.CaseName(expected))[..1],
        ];

        return accepted.Contains(answer, StringComparer.Ordinal) ? Verdict.Correct : Verdict.Wrong;
    }
}
