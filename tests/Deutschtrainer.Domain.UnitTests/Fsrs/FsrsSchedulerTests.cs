using Deutschtrainer.Domain.Fsrs;

namespace Deutschtrainer.Domain.UnitTests.Fsrs;

/// <summary>
/// Port of the scheduler tests in py-fsrs 6.3.4 <c>tests/test_basic.py</c> (test names kept for traceability).
/// Not ported: (de)serialisation, <c>repr</c>/<c>__eq__</c>, card ids, the optimizer, and <c>test_fuzz</c>, which
/// depends on Python's Mersenne Twister; fuzzing is covered through an injected random source instead.
/// </summary>
public sealed class FsrsSchedulerTests
{
    private static readonly DateTimeOffset Start = new(2022, 11, 29, 12, 30, 0, TimeSpan.Zero);
    private static readonly FsrsOptions NoFuzz = new() { EnableFuzzing = false };

    private static readonly Rating[] TestRatings1 =
    [
        Rating.Good, Rating.Good, Rating.Good, Rating.Good, Rating.Good, Rating.Good,
        Rating.Again, Rating.Again,
        Rating.Good, Rating.Good, Rating.Good, Rating.Good, Rating.Good,
    ];

    private static int IntervalDays(FsrsCard card) => FsrsScheduler.WholeDays(card.Due - card.LastReview!.Value);

    private static (FsrsCard Card, List<FsrsReview> Log) ReviewAtDue(FsrsScheduler scheduler, IEnumerable<Rating> ratings)
    {
        var card = FsrsCard.New(Start);
        var log = new List<FsrsReview>();
        foreach (var rating in ratings)
        {
            log.Add(new FsrsReview(rating, card.Due));
            card = scheduler.Review(card, rating, card.Due);
        }

        return (card, log);
    }

    [Fact]
    public void test_review_card()
    {
        var scheduler = new FsrsScheduler(NoFuzz);
        var card = FsrsCard.New(Start);
        var now = Start;
        var intervals = new List<int>();

        foreach (var rating in TestRatings1)
        {
            card = scheduler.Review(card, rating, now);
            intervals.Add(IntervalDays(card));
            now = card.Due;
        }

        Assert.Equal([0, 2, 11, 46, 163, 498, 0, 0, 2, 4, 7, 12, 21], intervals);
    }

    [Fact]
    public void test_repeated_correct_reviews()
    {
        var scheduler = new FsrsScheduler(NoFuzz);
        var card = FsrsCard.New(Start);

        for (var i = 0; i < 10; i++)
        {
            card = scheduler.Review(card, Rating.Easy, Start.AddTicks(i * 10)); // i microseconds
        }

        Assert.Equal(1.0, card.Difficulty);
    }

    [Fact]
    public void test_memo_state()
    {
        var scheduler = new FsrsScheduler(); // fuzzing on: it changes due dates, not the memory state
        Rating[] ratings = [Rating.Again, Rating.Good, Rating.Good, Rating.Good, Rating.Good, Rating.Good];
        int[] gaps = [0, 0, 1, 3, 8, 21];
        var card = FsrsCard.New(Start);
        var now = Start;

        for (var i = 0; i < ratings.Length; i++)
        {
            now += TimeSpan.FromDays(gaps[i]);
            card = scheduler.Review(card, ratings[i], now);
        }

        Assert.Equal(53.62691, card.Stability!.Value, 1e-4);
        Assert.Equal(6.3574867, card.Difficulty!.Value, 1e-4);
    }

    [Fact]
    public void test_repeat_default_arg()
    {
        var card = new FsrsScheduler().Review(FsrsCard.New(Start), Rating.Good, Start);

        Assert.True((card.Due - Start).TotalSeconds > 500); // due in about 10 minutes
    }

    [Fact]
    public void test_datetime_and_any_utc_tzinfo()
    {
        var scheduler = new FsrsScheduler(NoFuzz);

        // A non-UTC review time is rejected.
        Assert.Throws<ArgumentException>(() =>
            scheduler.Review(FsrsCard.New(Start), Rating.Good, new DateTimeOffset(2022, 11, 29, 12, 30, 0, TimeSpan.FromHours(1))));

        var card = scheduler.Review(FsrsCard.New(Start), Rating.Good, Start);
        Assert.Equal(TimeSpan.Zero, card.Due.Offset);
        Assert.Equal(TimeSpan.Zero, card.LastReview!.Value.Offset);
        Assert.True(card.Due >= card.LastReview);
    }

    [Fact]
    public void Unknown_rating_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FsrsScheduler().Review(FsrsCard.New(Start), (Rating)7, Start));
    }

    [Fact]
    public void Inconsistent_card_is_rejected()
    {
        var scheduler = new FsrsScheduler();
        var review = new FsrsCard(CardState.Review, null, null, null, Start, Start);
        var unknown = new FsrsCard((CardState)9, null, 1, 5, Start, Start);
        var learningWithoutStep = new FsrsCard(CardState.Learning, null, null, null, Start, null);

        Assert.Throws<InvalidOperationException>(() => scheduler.Review(review, Rating.Good, Start));
        Assert.Throws<ArgumentException>(() => scheduler.Review(unknown, Rating.Good, Start));
        Assert.Throws<InvalidOperationException>(() => scheduler.Review(learningWithoutStep, Rating.Good, Start));
    }

    [Fact]
    public void test_custom_scheduler_args()
    {
        var scheduler = new FsrsScheduler(new FsrsOptions { DesiredRetention = 0.9, MaximumInterval = 36500, EnableFuzzing = false });
        var card = FsrsCard.New(Start);
        var now = Start;
        var intervals = new List<int>();
        foreach (var rating in TestRatings1)
        {
            card = scheduler.Review(card, rating, now);
            intervals.Add(IntervalDays(card));
            now = card.Due;
        }

        Assert.Equal([0, 2, 11, 46, 163, 498, 0, 0, 2, 4, 7, 12, 21], intervals);

        double[] parameters2 =
        [
            0.1456, 0.4186, 1.1104, 4.1315, 5.2417, 1.3098, 0.8975, 0.0010, 1.5674, 0.0567, 0.9661,
            2.0275, 0.1592, 0.2446, 1.5071, 0.2272, 2.8755, 1.234, 0.56789, 0.1437, 0.2,
        ];
        var options2 = new FsrsOptions { Parameters = parameters2, DesiredRetention = 0.85, MaximumInterval = 3650 };
        var scheduler2 = new FsrsScheduler(options2);

        Assert.Equal(parameters2, scheduler2.Options.Parameters);
        Assert.Equal(0.85, scheduler2.Options.DesiredRetention);
        Assert.Equal(3650, scheduler2.Options.MaximumInterval);
    }

    [Fact]
    public void test_retrievability()
    {
        var scheduler = new FsrsScheduler();
        var card = FsrsCard.New(Start);

        Assert.Equal(CardState.Learning, card.State);
        Assert.Equal(0, scheduler.GetRetrievability(card, Start));

        card = scheduler.Review(card, Rating.Good, Start);
        Assert.Equal(CardState.Learning, card.State);
        Assert.InRange(scheduler.GetRetrievability(card, Start), 0, 1);

        card = scheduler.Review(card, Rating.Good, Start);
        Assert.Equal(CardState.Review, card.State);
        Assert.InRange(scheduler.GetRetrievability(card, Start), 0, 1);

        card = scheduler.Review(card, Rating.Again, Start);
        Assert.Equal(CardState.Relearning, card.State);
        Assert.InRange(scheduler.GetRetrievability(card, Start), 0, 1);
    }

    [Fact]
    public void Retrievability_decays_with_elapsed_days()
    {
        var scheduler = new FsrsScheduler(NoFuzz);
        var card = scheduler.Review(FsrsCard.New(Start), Rating.Easy, Start);

        var atReview = scheduler.GetRetrievability(card, Start);
        var atDue = scheduler.GetRetrievability(card, card.Due);
        var muchLater = scheduler.GetRetrievability(card, card.Due.AddDays(100));

        Assert.Equal(1.0, atReview, 1e-12);
        Assert.Equal(0.9, atDue, 0.02); // the interval targets 90% retention
        Assert.True(muchLater < atDue);
    }

    [Fact]
    public void test_good_learning_steps()
    {
        var scheduler = new FsrsScheduler();
        var card = FsrsCard.New(Start);
        Assert.Equal(CardState.Learning, card.State);
        Assert.Equal(0, card.Step);

        card = scheduler.Review(card, Rating.Good, card.Due);
        Assert.Equal(CardState.Learning, card.State);
        Assert.Equal(1, card.Step);
        Assert.Equal(6, Math.Round((card.Due - Start).TotalSeconds / 100)); // about 10 minutes

        card = scheduler.Review(card, Rating.Good, card.Due);
        Assert.Equal(CardState.Review, card.State);
        Assert.Null(card.Step);
        Assert.True(Math.Round((card.Due - Start).TotalSeconds / 3600) >= 24);
    }

    [Fact]
    public void test_again_learning_steps()
    {
        var card = new FsrsScheduler().Review(FsrsCard.New(Start), Rating.Again, Start);

        Assert.Equal(CardState.Learning, card.State);
        Assert.Equal(0, card.Step);
        Assert.Equal(6, Math.Round((card.Due - Start).TotalSeconds / 10)); // about 1 minute
    }

    [Fact]
    public void test_hard_learning_steps()
    {
        var card = new FsrsScheduler().Review(FsrsCard.New(Start), Rating.Hard, Start);

        Assert.Equal(CardState.Learning, card.State);
        Assert.Equal(0, card.Step);
        Assert.Equal(33, Math.Round((card.Due - Start).TotalSeconds / 10)); // about 5.5 minutes
    }

    [Fact]
    public void test_easy_learning_steps()
    {
        var card = new FsrsScheduler().Review(FsrsCard.New(Start), Rating.Easy, Start);

        Assert.Equal(CardState.Review, card.State);
        Assert.Null(card.Step);
        Assert.True(Math.Round((card.Due - Start).TotalSeconds / 86400) >= 1);
    }

    [Fact]
    public void test_review_state()
    {
        var scheduler = new FsrsScheduler(NoFuzz);
        var (card, _) = ReviewAtDue(scheduler, [Rating.Good, Rating.Good]);
        Assert.Equal(CardState.Review, card.State);
        Assert.Null(card.Step);

        var prevDue = card.Due;
        card = scheduler.Review(card, Rating.Good, card.Due);
        Assert.Equal(CardState.Review, card.State);
        Assert.True(Math.Round((card.Due - prevDue).TotalSeconds / 3600) >= 24);

        prevDue = card.Due;
        card = scheduler.Review(card, Rating.Again, card.Due);
        Assert.Equal(CardState.Relearning, card.State);
        Assert.Equal(10, Math.Round((card.Due - prevDue).TotalMinutes));
    }

    [Fact]
    public void test_relearning()
    {
        var scheduler = new FsrsScheduler(NoFuzz);
        var (card, _) = ReviewAtDue(scheduler, [Rating.Good, Rating.Good, Rating.Good]);

        var prevDue = card.Due;
        card = scheduler.Review(card, Rating.Again, card.Due);
        Assert.Equal(CardState.Relearning, card.State);
        Assert.Equal(0, card.Step);
        Assert.Equal(10, Math.Round((card.Due - prevDue).TotalMinutes));

        prevDue = card.Due;
        card = scheduler.Review(card, Rating.Again, card.Due);
        Assert.Equal(CardState.Relearning, card.State);
        Assert.Equal(0, card.Step);
        Assert.Equal(10, Math.Round((card.Due - prevDue).TotalMinutes));

        prevDue = card.Due;
        card = scheduler.Review(card, Rating.Good, card.Due);
        Assert.Equal(CardState.Review, card.State);
        Assert.Null(card.Step);
        Assert.True(Math.Round((card.Due - prevDue).TotalSeconds / 3600) >= 24);
    }

    [Theory]
    [InlineData(0.0, 8)]
    [InlineData(0.1999, 8)]
    [InlineData(0.2, 9)]
    [InlineData(0.7999, 11)]
    [InlineData(0.8, 12)]
    [InlineData(0.9999999, 12)]
    public void test_fuzzed_interval_edges(double randomValue, int expectedDays)
    {
        // A 10-day interval has a fuzz range of 8 to 12 days, five days with equal chances.
        var scheduler = new FsrsScheduler(random: () => randomValue);

        Assert.Equal(expectedDays, scheduler.GetFuzzedInterval(TimeSpan.FromDays(10)).Days);
    }

    [Theory]
    [InlineData(3, 2, 4)]
    [InlineData(10, 8, 12)]
    [InlineData(30, 27, 33)]
    [InlineData(100, 93, 107)]
    public void test_fuzzed_interval_stays_in_fuzz_range(int intervalDays, int minIvl, int maxIvl)
    {
        var rng = new Random(42);
        var scheduler = new FsrsScheduler(random: rng.NextDouble);

        var seen = Enumerable.Range(0, 2000)
            .Select(_ => scheduler.GetFuzzedInterval(TimeSpan.FromDays(intervalDays)).Days)
            .ToHashSet();

        Assert.Equal(Enumerable.Range(minIvl, maxIvl - minIvl + 1).ToHashSet(), seen);
    }

    [Fact]
    public void Short_intervals_are_not_fuzzed()
    {
        var scheduler = new FsrsScheduler(random: () => 0.99);

        Assert.Equal(TimeSpan.FromDays(2), scheduler.GetFuzzedInterval(TimeSpan.FromDays(2)));
    }

    [Fact]
    public void Fuzzing_is_applied_to_review_intervals()
    {
        var low = new FsrsScheduler(random: () => 0.0);
        var high = new FsrsScheduler(random: () => 0.9999);
        var (lowCard, _) = ReviewAtDue(low, [Rating.Good, Rating.Good, Rating.Good]);
        var (highCard, _) = ReviewAtDue(high, [Rating.Good, Rating.Good, Rating.Good]);

        Assert.True(IntervalDays(lowCard) < IntervalDays(highCard));
    }

    [Fact]
    public void test_no_learning_steps()
    {
        var scheduler = new FsrsScheduler(new FsrsOptions { LearningSteps = [] });
        Assert.Empty(scheduler.Options.LearningSteps);

        var card = scheduler.Review(FsrsCard.New(Start), Rating.Again, Start);

        Assert.Equal(CardState.Review, card.State);
        Assert.True(IntervalDays(card) >= 1);
    }

    [Fact]
    public void test_no_relearning_steps()
    {
        var scheduler = new FsrsScheduler(new FsrsOptions { RelearningSteps = [] });
        Assert.Empty(scheduler.Options.RelearningSteps);

        var card = scheduler.Review(FsrsCard.New(Start), Rating.Good, Start);
        Assert.Equal(CardState.Learning, card.State);
        card = scheduler.Review(card, Rating.Good, card.Due);
        Assert.Equal(CardState.Review, card.State);
        card = scheduler.Review(card, Rating.Again, card.Due);
        Assert.Equal(CardState.Review, card.State);
        Assert.True(IntervalDays(card) >= 1);
    }

    [Fact]
    public void test_one_card_multiple_schedulers()
    {
        var twoLearning = new FsrsScheduler(new FsrsOptions { LearningSteps = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10)] });
        var oneLearning = new FsrsScheduler(new FsrsOptions { LearningSteps = [TimeSpan.FromMinutes(1)] });
        var noLearning = new FsrsScheduler(new FsrsOptions { LearningSteps = [] });
        var twoRelearning = new FsrsScheduler(new FsrsOptions { RelearningSteps = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10)] });
        var oneRelearning = new FsrsScheduler(new FsrsOptions { RelearningSteps = [TimeSpan.FromMinutes(1)] });
        var noRelearning = new FsrsScheduler(new FsrsOptions { RelearningSteps = [] });
        var card = FsrsCard.New(Start);

        card = twoLearning.Review(card, Rating.Good, Start);
        Assert.Equal((CardState.Learning, 1), (card.State, card.Step));

        card = oneLearning.Review(card, Rating.Again, Start);
        Assert.Equal((CardState.Learning, 0), (card.State, card.Step));

        card = noLearning.Review(card, Rating.Hard, Start);
        Assert.Equal((CardState.Review, (int?)null), (card.State, card.Step));

        card = twoRelearning.Review(card, Rating.Again, Start);
        Assert.Equal((CardState.Relearning, 0), (card.State, card.Step));

        card = twoRelearning.Review(card, Rating.Good, Start);
        Assert.Equal((CardState.Relearning, 1), (card.State, card.Step));

        card = oneRelearning.Review(card, Rating.Again, Start);
        Assert.Equal((CardState.Relearning, 0), (card.State, card.Step));

        card = noRelearning.Review(card, Rating.Hard, Start);
        Assert.Equal((CardState.Review, (int?)null), (card.State, card.Step));
    }

    [Fact]
    public void Card_with_more_steps_than_the_scheduler_graduates_on_a_passing_rating()
    {
        // Edge case in py-fsrs: a card scheduled earlier with more learning steps than this scheduler has.
        var oneLearning = new FsrsScheduler(new FsrsOptions { LearningSteps = [TimeSpan.FromMinutes(1)] });
        var stale = new FsrsCard(CardState.Learning, 3, 2.0, 5.0, Start, Start);

        var passed = oneLearning.Review(stale, Rating.Hard, Start);
        var failed = oneLearning.Review(stale, Rating.Again, Start);

        Assert.Equal(CardState.Review, passed.State);
        Assert.Equal((CardState.Learning, 0), (failed.State, failed.Step));
    }

    [Fact]
    public void test_maximum_interval()
    {
        var scheduler = new FsrsScheduler(new FsrsOptions { MaximumInterval = 100 });
        var card = FsrsCard.New(Start);

        foreach (var rating in new[] { Rating.Easy, Rating.Good, Rating.Easy, Rating.Good })
        {
            card = scheduler.Review(card, rating, card.Due);
            Assert.True(IntervalDays(card) <= 100);
        }
    }

    [Fact]
    public void test_stability_lower_bound()
    {
        var scheduler = new FsrsScheduler();
        var card = FsrsCard.New(Start);

        for (var i = 0; i < 1000; i++)
        {
            card = scheduler.Review(card, Rating.Again, card.Due.AddDays(1));
            Assert.True(card.Stability >= FsrsScheduler.StabilityMin);
        }
    }

    [Fact]
    public void test_same_day_hard_review_does_not_decrease_stability()
    {
        var scheduler = new FsrsScheduler(new FsrsOptions { LearningSteps = [] });
        var at = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var card = scheduler.Review(FsrsCard.New(at), Rating.Good, at);
        var previous = card.Stability;

        card = scheduler.Review(card, Rating.Hard, at.AddMinutes(1));

        Assert.Equal(previous, card.Stability);
    }

    [Fact]
    public void test_scheduler_parameter_validation()
    {
        static FsrsOptions With(Action<double[]> change)
        {
            var p = FsrsOptions.DefaultParameters.ToArray();
            change(p);
            return new FsrsOptions { Parameters = p };
        }

        Assert.NotNull(new FsrsScheduler(new FsrsOptions { Parameters = FsrsOptions.DefaultParameters }));
        Assert.Throws<ArgumentException>(() => new FsrsScheduler(With(p => p[6] = 100)));
        Assert.Throws<ArgumentException>(() => new FsrsScheduler(With(p => p[10] = -42)));
        Assert.Throws<ArgumentException>(() => new FsrsScheduler(With(p => { p[0] = 0; p[3] = 101; })));
        Assert.Throws<ArgumentException>(() => new FsrsScheduler(new FsrsOptions { Parameters = [] }));
        Assert.Throws<ArgumentException>(() => new FsrsScheduler(new FsrsOptions { Parameters = FsrsOptions.DefaultParameters.Take(20).ToArray() }));
        Assert.Throws<ArgumentException>(() => new FsrsScheduler(new FsrsOptions { Parameters = [.. FsrsOptions.DefaultParameters, 1, 2, 3] }));
    }

    [Fact]
    public void test_learning_card_rate_hard_one_learning_step()
    {
        var step = TimeSpan.FromMinutes(10);
        var card = new FsrsScheduler(new FsrsOptions { LearningSteps = [step] }).Review(FsrsCard.New(Start), Rating.Hard, Start);

        Assert.Equal(CardState.Learning, card.State);
        Assert.Equal(step * 1.5, card.Due - Start);
    }

    [Fact]
    public void test_learning_card_rate_hard_second_learning_step()
    {
        var first = TimeSpan.FromMinutes(1);
        var second = TimeSpan.FromMinutes(10);
        var scheduler = new FsrsScheduler(new FsrsOptions { LearningSteps = [first, second] });

        var card = scheduler.Review(FsrsCard.New(Start), Rating.Good, Start);
        Assert.Equal((CardState.Learning, 1), (card.State, card.Step));

        var dueAfterFirst = card.Due;
        card = scheduler.Review(card, Rating.Hard, dueAfterFirst);

        Assert.Equal((CardState.Learning, 1), (card.State, card.Step));
        Assert.Equal(second, card.Due - dueAfterFirst);
    }

    [Fact]
    public void test_long_term_stability_learning_state()
    {
        var scheduler = new FsrsScheduler();
        var card = scheduler.Review(FsrsCard.New(Start), Rating.Easy, Start);
        Assert.Equal(CardState.Review, card.State);

        card = scheduler.Review(card, Rating.Again, card.Due);
        Assert.Equal(CardState.Relearning, card.State);

        card = scheduler.Review(card, Rating.Good, card.Due.AddDays(1)); // a full day late
        Assert.Equal(CardState.Review, card.State);
    }

    [Fact]
    public void Learning_card_reviewed_a_day_later_uses_long_term_stability()
    {
        var scheduler = new FsrsScheduler(NoFuzz);
        var card = scheduler.Review(FsrsCard.New(Start), Rating.Good, Start);
        Assert.Equal(CardState.Learning, card.State);

        var sameDay = scheduler.Review(card, Rating.Good, card.Due);
        var nextDay = scheduler.Review(card, Rating.Good, Start.AddDays(2));

        Assert.NotEqual(sameDay.Stability, nextDay.Stability);
        Assert.True(nextDay.Stability > sameDay.Stability);
    }

    [Fact]
    public void test_relearning_card_rate_hard_one_relearning_step()
    {
        var step = TimeSpan.FromMinutes(10);
        var scheduler = new FsrsScheduler(new FsrsOptions { RelearningSteps = [step] });

        var card = scheduler.Review(FsrsCard.New(Start), Rating.Easy, Start);
        Assert.Equal(CardState.Review, card.State);
        card = scheduler.Review(card, Rating.Again, card.Due);
        Assert.Equal((CardState.Relearning, 0), (card.State, card.Step));

        var prevDue = card.Due;
        card = scheduler.Review(card, Rating.Hard, prevDue);

        Assert.Equal((CardState.Relearning, 0), (card.State, card.Step));
        Assert.Equal(step * 1.5, card.Due - prevDue);
    }

    [Fact]
    public void test_relearning_card_rate_hard_two_relearning_steps()
    {
        var first = TimeSpan.FromMinutes(1);
        var second = TimeSpan.FromMinutes(10);
        var scheduler = new FsrsScheduler(new FsrsOptions { RelearningSteps = [first, second] });

        var card = scheduler.Review(FsrsCard.New(Start), Rating.Easy, Start);
        card = scheduler.Review(card, Rating.Again, card.Due);
        Assert.Equal((CardState.Relearning, 0), (card.State, card.Step));

        var prevDue = card.Due;
        card = scheduler.Review(card, Rating.Hard, prevDue);
        Assert.Equal((CardState.Relearning, 0), (card.State, card.Step));
        Assert.Equal((first + second) / 2.0, card.Due - prevDue);

        card = scheduler.Review(card, Rating.Good, card.Due);
        Assert.Equal((CardState.Relearning, 1), (card.State, card.Step));

        prevDue = card.Due;
        card = scheduler.Review(card, Rating.Hard, prevDue);
        Assert.Equal((CardState.Relearning, 1), (card.State, card.Step));
        Assert.Equal(second, card.Due - prevDue);

        card = scheduler.Review(card, Rating.Easy, prevDue);
        Assert.Equal((CardState.Review, (int?)null), (card.State, card.Step));
    }

    [Fact]
    public void test_reschedule_card_same_scheduler()
    {
        var scheduler = new FsrsScheduler(NoFuzz);
        var (card, log) = ReviewAtDue(scheduler, TestRatings1);

        var rescheduled = scheduler.Reschedule(Start, log.AsEnumerable().Reverse()); // order doesn't matter

        Assert.NotSame(card, rescheduled);
        Assert.Equal(card, rescheduled);
    }

    [Fact]
    public void test_reschedule_card_different_parameters()
    {
        var (card, log) = ReviewAtDue(new FsrsScheduler(NoFuzz), TestRatings1);
        double[] different =
        [
            0.12340357383516173, 1.2931, 2.397673571899466, 8.2956, 6.686820427099132, 0.45021679958387956,
            3.077875127553957, 0.053520395733247045, 1.6539992229052127, 0.1466206769107436, 0.6300772488850335,
            1.611965002575047, 0.012840136810798864, 0.34853762746216305, 1.8878958285806287, 0.8546376191171063,
            1.8729, 0.6748536823468675, 0.20451266082721842, 0.22622814695113844, 0.46030603398979064,
        ];

        // Upstream leaves fuzzing on here, so the due dates (21 ± 3 vs 19 ± 3 days) can collide by chance.
        var rescheduled = new FsrsScheduler(new FsrsOptions { Parameters = different, EnableFuzzing = false }).Reschedule(Start, log);

        Assert.Equal(card.State, rescheduled.State);
        Assert.Equal(card.Step, rescheduled.Step);
        Assert.NotEqual(card.Stability, rescheduled.Stability);
        Assert.NotEqual(card.Difficulty, rescheduled.Difficulty);
        Assert.Equal(card.LastReview, rescheduled.LastReview);
        Assert.NotEqual(card.Due, rescheduled.Due);
    }

    [Fact]
    public void test_reschedule_card_different_desired_retention()
    {
        var (card, log) = ReviewAtDue(new FsrsScheduler(NoFuzz), TestRatings1);

        var rescheduled = new FsrsScheduler(new FsrsOptions { DesiredRetention = 0.8 }).Reschedule(Start, log);

        Assert.Equal(card.State, rescheduled.State);
        Assert.Equal(card.Step, rescheduled.Step);
        Assert.Equal(card.Stability, rescheduled.Stability);
        Assert.Equal(card.Difficulty, rescheduled.Difficulty);
        Assert.Equal(card.LastReview, rescheduled.LastReview);
        Assert.True(card.Due < rescheduled.Due);
    }

    [Fact]
    public void test_reschedule_card_different_learning_steps()
    {
        var (card, log) = ReviewAtDue(new FsrsScheduler(NoFuzz), TestRatings1);
        var steps = Enumerable.Repeat(TimeSpan.FromMinutes(1), log.Count).ToArray();

        var rescheduled = new FsrsScheduler(new FsrsOptions { LearningSteps = steps }).Reschedule(Start, log);

        Assert.NotEqual(card.State, rescheduled.State);
        Assert.NotEqual(card.Step, rescheduled.Step);
        Assert.Equal(card.Stability, rescheduled.Stability);
        Assert.Equal(card.Difficulty, rescheduled.Difficulty);
        Assert.Equal(card.LastReview, rescheduled.LastReview);
        Assert.True(card.Due > rescheduled.Due);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(-1, -1)]
    [InlineData(86_399, 0)]
    [InlineData(86_400, 1)]
    [InlineData(-86_400, -1)]
    [InlineData(-86_401, -2)]
    public void WholeDays_floors_like_python_timedelta_days(int seconds, int expected)
    {
        Assert.Equal(expected, FsrsScheduler.WholeDays(TimeSpan.FromSeconds(seconds)));
    }
}
