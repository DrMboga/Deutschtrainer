using Deutschtrainer.Domain.Fsrs;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Application.Reviews;

/// <summary>A user's progress on one skill.</summary>
/// <param name="Id">The skill.</param>
/// <param name="Card">The FSRS memory state.</param>
/// <param name="Version">0 when seeded, +1 per saved review. Used for optimistic locking.</param>
public sealed record SkillState(SkillId Id, FsrsCard Card, int Version);

public enum ReviewChannel { Pwa, Telegram }

/// <summary>One answered exercise, kept for statistics (SPEC §4.2, ReviewLog).</summary>
public sealed record ReviewLogEntry(
    SkillId SkillId,
    DateTimeOffset ReviewedAt,
    Rating Rating,
    bool Correct,
    TimeSpan Latency,
    ReviewChannel Channel);

public interface ISkillRepository
{
    /// <summary>Skills with due ≤ <paramref name="now"/>, oldest first. May lag a moment behind the latest write.</summary>
    Task<IReadOnlyList<SkillState>> GetDueAsync(string userId, DateTimeOffset now, int limit, CancellationToken cancellationToken);

    Task<SkillState?> GetAsync(string userId, SkillId skillId, CancellationToken cancellationToken);

    /// <summary>The ids of all skills the user has, due or not. Always up to date.</summary>
    Task<IReadOnlySet<SkillId>> GetIdsAsync(string userId, CancellationToken cancellationToken);

    /// <summary>
    /// Stores new skills and never overwrites existing progress. If a concurrent request is creating the same
    /// skills, that request wins and this one is a no-op for the affected batch.
    /// </summary>
    Task CreateAsync(string userId, IReadOnlyList<SkillState> skills, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the new state and the log entry together, or neither.
    /// Returns <see langword="false"/> when the stored version is not <c>reviewed.Version - 1</c>.
    /// </summary>
    Task<bool> SaveReviewAsync(string userId, SkillState reviewed, ReviewLogEntry log, CancellationToken cancellationToken);
}
