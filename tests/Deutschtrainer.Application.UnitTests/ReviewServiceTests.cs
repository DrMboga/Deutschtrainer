using Deutschtrainer.Application.Reviews;
using Deutschtrainer.Domain.Exercises;
using Deutschtrainer.Domain.Fsrs;
using Deutschtrainer.Domain.Grammar;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Application.UnitTests;

public sealed class ReviewServiceTests
{
    private const string User = "u1";
    private static readonly DateTimeOffset Start = new(2026, 12, 28, 19, 30, 0, TimeSpan.Zero);
    private static readonly SkillId KannIch = SkillId.Conj("koennen", Person.Ich, Tense.Praesens);

    private readonly FixedClock _clock = new(Start);
    private readonly InMemorySkills _skills = new();
    private readonly ReviewService _service;

    public ReviewServiceTests()
    {
        _service = new ReviewService(
            _skills, new SkillSeeder(_skills, SkillCatalog.Current), SkillCatalog.Current,
            TemplateExercises.Current, new FsrsScheduler(), _clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static SubmitAnswer Answer(string answer, int version = 0, double seconds = 3) =>
        new(KannIch, version, [answer], TimeSpan.FromSeconds(seconds), ReviewChannel.Pwa);

    private void HaveKannIch() => _skills.States[KannIch] = new SkillState(KannIch, FsrsCard.New(Start), 0);

    [Fact]
    public async Task First_queue_seeds_all_CONJ_skills_and_returns_the_first_daily_batch()
    {
        var queue = await _service.GetQueueAsync(User, 100, Ct);

        Assert.Equal(114, _skills.States.Count);
        Assert.Equal(12, queue.Count);
        Assert.All(queue, item => Assert.Contains("___", item.Prompt, StringComparison.Ordinal));
        // The stored order is the returned order.
        Assert.Equal(queue, await _service.GetQueueAsync(User, 100, Ct));
    }

    [Fact]
    public async Task Queue_respects_the_limit_also_on_the_first_run()
    {
        Assert.Equal(5, (await _service.GetQueueAsync(User, 5, Ct)).Count);
        Assert.Equal(5, (await _service.GetQueueAsync(User, 5, Ct)).Count);
    }

    [Fact]
    public async Task All_114_skills_are_due_after_ten_days_with_twelve_more_each_midnight()
    {
        await _service.GetQueueAsync(User, 1, Ct);
        int DueAt(DateTimeOffset time) => _skills.States.Values.Count(s => s.Card.Due <= time);

        var midnight = new DateTimeOffset(2026, 12, 29, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(12, DueAt(midnight.AddSeconds(-1)));
        Assert.Equal(24, DueAt(midnight.AddSeconds(1)));
        Assert.Equal(108, DueAt(midnight.AddDays(7).AddSeconds(1)));
        Assert.Equal(114, DueAt(midnight.AddDays(8).AddSeconds(1)));
    }

    [Fact]
    public void Seed_plan_is_stable_and_mixes_verbs()
    {
        var ids = SkillCatalog.Current.Seedable.Select(s => s.Id).ToArray();
        var plan = SkillSeeder.Plan(ids, Start);

        Assert.Equal(plan, SkillSeeder.Plan(ids.Reverse(), Start));
        Assert.True(plan.Take(12).Select(s => s.Id.Parts[0]).Distinct().Count() >= 5);
    }

    [Fact]
    public async Task Interrupted_seeding_is_completed_once_nothing_is_due()
    {
        _skills.States[KannIch] = new SkillState(KannIch, FsrsCard.New(Start.AddDays(3)), 4);

        await _service.GetQueueAsync(User, 20, Ct);

        Assert.Equal(114, _skills.States.Count);
        Assert.Equal(4, _skills.States[KannIch].Version);
    }

    [Theory]
    [InlineData("kann", 1, Rating.Easy, true)]
    [InlineData("kann", 3, Rating.Good, true)]
    [InlineData("kann", 7, Rating.Hard, true)]
    [InlineData("Kann", 3, Rating.Hard, true)]
    [InlineData("könne", 1, Rating.Again, false)]
    public async Task Answer_is_rated_scheduled_and_logged(string answer, double seconds, Rating rating, bool correct)
    {
        HaveKannIch();

        var result = await _service.SubmitAsync(User, Answer(answer, seconds: seconds), Ct);

        Assert.Equal(AnswerStatus.Saved, result.Status);
        Assert.Equal(rating, result.Evaluation!.Rating);
        Assert.Equal("kann", result.Evaluation.Checks.Single().Expected);
        Assert.True(result.Evaluation.NextDue > Start);

        var state = _skills.States[KannIch];
        Assert.Equal(1, state.Version);
        Assert.Equal(result.Evaluation.NextDue, state.Card.Due);
        Assert.Equal(
            new ReviewLogEntry(KannIch, Start, rating, correct, TimeSpan.FromSeconds(seconds), ReviewChannel.Pwa),
            _skills.Logs.Single());
    }

    [Fact]
    public async Task Repeated_submit_is_a_conflict_and_is_not_logged_twice()
    {
        HaveKannIch();
        await _service.SubmitAsync(User, Answer("kann"), Ct);

        var second = await _service.SubmitAsync(User, Answer("kann"), Ct);

        Assert.Equal(new AnswerResult(AnswerStatus.Conflict), second);
        Assert.Single(_skills.Logs);
    }

    [Fact]
    public async Task Losing_a_race_in_the_write_is_a_conflict()
    {
        HaveKannIch();
        _skills.LoseNextRace = true;

        Assert.Equal(AnswerStatus.Conflict, (await _service.SubmitAsync(User, Answer("kann"), Ct)).Status);
    }

    [Fact]
    public async Task Unknown_or_unseeded_skill_is_not_found()
    {
        Assert.Equal(AnswerStatus.NotFound, (await _service.SubmitAsync(User, Answer("kann"), Ct)).Status);

        var unknown = Answer("kann") with { SkillId = SkillId.Parse("CONJ#gehen#ich#PRAES") };
        Assert.Equal(AnswerStatus.NotFound, (await _service.SubmitAsync(User, unknown, Ct)).Status);
    }

    [Fact]
    public async Task Invalid_input_is_rejected()
    {
        HaveKannIch();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.GetQueueAsync(User, 0, Ct));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.GetQueueAsync(User, 101, Ct));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.SubmitAsync(User, Answer("kann", seconds: -1), Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.SubmitAsync(User, Answer("kann") with { Answers = [] }, Ct));
    }

    [Fact]
    public async Task Sentence_changes_after_a_review()
    {
        HaveKannIch();
        var before = Assert.Single(await _service.GetQueueAsync(User, 10, Ct));
        await _service.SubmitAsync(User, Answer("kann"), Ct);
        _clock.Now = _skills.States[KannIch].Card.Due;

        var after = Assert.Single(await _service.GetQueueAsync(User, 10, Ct));

        Assert.Equal(1, after.Version);
        Assert.NotEqual(before.Prompt, after.Prompt);
    }
}
