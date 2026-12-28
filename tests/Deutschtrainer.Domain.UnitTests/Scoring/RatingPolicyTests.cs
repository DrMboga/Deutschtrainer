using Deutschtrainer.Domain.Checking;
using Deutschtrainer.Domain.Fsrs;
using Deutschtrainer.Domain.Scoring;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Domain.UnitTests.Scoring;

public sealed class RatingPolicyTests
{
    private static readonly RatingThresholds Conj = RatingThresholds.For(SkillType.Conj);

    [Theory]
    [InlineData(Verdict.Wrong, 1_000, Rating.Again)]
    [InlineData(Verdict.Wrong, 20_000, Rating.Again)]
    [InlineData(Verdict.Tolerated, 1_000, Rating.Hard)]   // a tolerated variant is never Easy
    [InlineData(Verdict.Tolerated, 4_000, Rating.Hard)]
    [InlineData(Verdict.Correct, 1_999, Rating.Easy)]
    [InlineData(Verdict.Correct, 2_000, Rating.Good)]     // boundaries are Good
    [InlineData(Verdict.Correct, 4_000, Rating.Good)]
    [InlineData(Verdict.Correct, 6_000, Rating.Good)]
    [InlineData(Verdict.Correct, 6_001, Rating.Hard)]
    public void Rates_conjugation_answers(Verdict verdict, int latencyMs, Rating expected)
    {
        Assert.Equal(expected, RatingPolicy.Rate(verdict, TimeSpan.FromMilliseconds(latencyMs), Conj));
    }

    [Fact]
    public void Thresholds_differ_per_skill_type()
    {
        Assert.Equal(new RatingThresholds(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(6)), Conj);
        Assert.Equal(TimeSpan.FromSeconds(10), RatingThresholds.For(SkillType.WordRuDe).Slow);
        Assert.Equal(TimeSpan.FromSeconds(15), RatingThresholds.For(SkillType.WordContext).Slow);
    }

    [Fact]
    public void Combine_takes_the_worst_rating()
    {
        Assert.Equal(Rating.Hard, RatingPolicy.Combine([Rating.Easy, Rating.Hard, Rating.Good]));
        Assert.Equal(Rating.Again, RatingPolicy.Combine([Rating.Easy, Rating.Again]));
        Assert.Equal(Rating.Again, RatingPolicy.Combine([]));
    }
}
