using Deutschtrainer.Domain.Checking;
using Deutschtrainer.Domain.Exercises;
using Deutschtrainer.Domain.Fsrs;
using Deutschtrainer.Domain.Scoring;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Application.Reviews;

/// <summary>A due skill with its exercise. The expected answer is left out on purpose.</summary>
/// <param name="SkillId">The skill to answer.</param>
/// <param name="Version">Send it back with the answer, see <see cref="SubmitAnswer"/>.</param>
/// <param name="Prompt">The sentence with the gap.</param>
/// <param name="Hint">What to put in the gap.</param>
public sealed record QueueItem(SkillId SkillId, int Version, string Prompt, string Hint);

/// <param name="SkillId">The answered skill.</param>
/// <param name="Version">The version from the queue. A repeated or outdated submit no longer matches and is rejected.</param>
/// <param name="Answers">One answer per gap.</param>
/// <param name="Latency">Time from showing the prompt to submitting.</param>
/// <param name="Channel">Where the answer came from.</param>
public sealed record SubmitAnswer(
    SkillId SkillId, int Version, IReadOnlyList<string> Answers, TimeSpan Latency, ReviewChannel Channel);

public enum AnswerStatus
{
    Saved,

    /// <summary>The user has no such skill.</summary>
    NotFound,

    /// <summary>The skill was already reviewed since it was queued. Nothing was saved.</summary>
    Conflict,
}

public sealed record AnswerEvaluation(IReadOnlyList<AnswerCheck> Checks, Rating Rating, DateTimeOffset NextDue);

/// <summary><paramref name="Evaluation"/> is set only when <paramref name="Status"/> is Saved.</summary>
public sealed record AnswerResult(AnswerStatus Status, AnswerEvaluation? Evaluation = null);

/// <summary>The review session: what is due, and what happens to an answer (SPEC §4.4, flow 3).</summary>
public sealed class ReviewService(
    ISkillRepository repository,
    SkillSeeder seeder,
    SkillCatalog catalog,
    TemplateExercises templates,
    FsrsScheduler scheduler,
    TimeProvider clock)
{
    public const int MaxQueueLimit = 100;

    public async Task<IReadOnlyList<QueueItem>> GetQueueAsync(string userId, int limit, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaxQueueLimit);

        var now = clock.GetUtcNow();
        var due = await repository.GetDueAsync(userId, now, limit, cancellationToken).ConfigureAwait(false);
        if (due.Count == 0)
        {
            // First run, a seeding that was cut short, or skills added to the catalog later.
            // Use the returned skills rather than querying again: the due index may not have caught up yet.
            var seeded = await seeder.EnsureSeededAsync(userId, now, cancellationToken).ConfigureAwait(false);
            due = [.. seeded.Where(s => s.Card.Due <= now).Take(limit)];
        }

        return
        [
            .. from state in due
               let skill = catalog.Find(state.Id)
               where skill is not null
               // The version grows with every review, so the sentence changes each time.
               let exercise = templates.Create(skill, state.Version)
               select new QueueItem(state.Id, state.Version, exercise.Prompt, exercise.Hint),
        ];
    }

    public async Task<AnswerResult> SubmitAsync(string userId, SubmitAnswer command, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentOutOfRangeException.ThrowIfLessThan(command.Latency, TimeSpan.Zero);
        if (command.Answers.Count == 0)
        {
            throw new ArgumentException("At least one answer is required.", nameof(command));
        }

        if (catalog.Find(command.SkillId) is not { } skill
            || await repository.GetAsync(userId, skill.Id, cancellationToken).ConfigureAwait(false) is not { } state)
        {
            return new AnswerResult(AnswerStatus.NotFound);
        }

        if (state.Version != command.Version)
        {
            return new AnswerResult(AnswerStatus.Conflict);
        }

        var now = clock.GetUtcNow();
        var thresholds = RatingThresholds.For(skill.Id.Type);
        AnswerCheck[] checks = [.. command.Answers.Select(a => AnswerChecker.Check(skill, a))];
        var rating = RatingPolicy.Combine(checks.Select(c => RatingPolicy.Rate(c.Verdict, command.Latency, thresholds)));

        var reviewed = new SkillState(skill.Id, scheduler.Review(state.Card, rating, now), state.Version + 1);
        var log = new ReviewLogEntry(
            skill.Id, now, rating, checks.All(c => c.IsCorrect), command.Latency, command.Channel);

        // The version is checked again inside the write: two parallel submits can both get this far.
        return await repository.SaveReviewAsync(userId, reviewed, log, cancellationToken).ConfigureAwait(false)
            ? new AnswerResult(AnswerStatus.Saved, new AnswerEvaluation(checks, rating, reviewed.Card.Due))
            : new AnswerResult(AnswerStatus.Conflict);
    }
}
