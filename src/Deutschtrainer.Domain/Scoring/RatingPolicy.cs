using Deutschtrainer.Domain.Checking;
using Deutschtrainer.Domain.Fsrs;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Domain.Scoring;

/// <summary>Answer-time bounds: faster than <see cref="Fast"/> is Easy, slower than <see cref="Slow"/> is Hard.</summary>
public sealed record RatingThresholds(TimeSpan Fast, TimeSpan Slow)
{
    /// <summary>Defaults per skill type (SPEC §2.3: CONJ fast &lt; 2 s, slow &gt; 6 s). Overridable in Settings later.</summary>
    public static RatingThresholds For(SkillType type) => type switch
    {
        SkillType.Conj or SkillType.CaseArt or SkillType.AdjEnd or SkillType.PrepCase or SkillType.WordGender =>
            new(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(6)),
        SkillType.WordRuDe or SkillType.WordDeRu => new(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(10)),
        _ => new(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)),
    };
}

/// <summary>Derives the FSRS rating from correctness and latency; the user never presses Again/Hard/Good/Easy.</summary>
public static class RatingPolicy
{
    public static Rating Rate(Verdict verdict, TimeSpan latency, RatingThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);

        return verdict switch
        {
            Verdict.Wrong => Rating.Again,
            Verdict.Tolerated => Rating.Hard,
            _ when latency > thresholds.Slow => Rating.Hard,
            _ when latency < thresholds.Fast => Rating.Easy,
            _ => Rating.Good,
        };
    }

    /// <summary>
    /// The rating for an exercise with several gaps for the same skill: the worst gap decides, so one
    /// wrong gap is enough for Again.
    /// </summary>
    public static Rating Combine(IEnumerable<Rating> ratings) =>
        ratings.DefaultIfEmpty(Rating.Again).Min();
}
