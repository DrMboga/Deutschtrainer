using Deutschtrainer.Application.Reviews;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Application.UnitTests;

internal sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>In-memory repository for one user.</summary>
internal sealed class InMemorySkills : ISkillRepository
{
    public Dictionary<SkillId, SkillState> States { get; } = [];
    public List<ReviewLogEntry> Logs { get; } = [];

    /// <summary>Simulates another request saving between this request's read and its write.</summary>
    public bool LoseNextRace { get; set; }

    public Task<IReadOnlyList<SkillState>> GetDueAsync(string userId, DateTimeOffset now, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SkillState>>(
            [.. States.Values.Where(s => s.Card.Due <= now).OrderBy(s => s.Card.Due).Take(limit)]);

    public Task<SkillState?> GetAsync(string userId, SkillId skillId, CancellationToken cancellationToken) =>
        Task.FromResult(States.GetValueOrDefault(skillId));

    public Task<IReadOnlySet<SkillId>> GetIdsAsync(string userId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlySet<SkillId>>(States.Keys.ToHashSet());

    public Task CreateAsync(string userId, IReadOnlyList<SkillState> skills, CancellationToken cancellationToken)
    {
        foreach (var skill in skills)
        {
            States.TryAdd(skill.Id, skill);
        }

        return Task.CompletedTask;
    }

    public Task<bool> SaveReviewAsync(string userId, SkillState reviewed, ReviewLogEntry log, CancellationToken cancellationToken)
    {
        if (LoseNextRace || States[reviewed.Id].Version != reviewed.Version - 1)
        {
            return Task.FromResult(false);
        }

        States[reviewed.Id] = reviewed;
        Logs.Add(log);
        return Task.FromResult(true);
    }
}
