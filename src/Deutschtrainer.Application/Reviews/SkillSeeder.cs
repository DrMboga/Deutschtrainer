using System.Security.Cryptography;
using System.Text;
using Deutschtrainer.Domain.Fsrs;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Application.Reviews;

/// <summary>
/// Gives a user the seedable grammar skills they don't have yet. First due dates are spread at
/// <see cref="NewSkillsPerDay"/> per day, so new skills don't crowd out real reviews (SPEC §10).
/// </summary>
public sealed class SkillSeeder(ISkillRepository repository, SkillCatalog catalog)
{
    public const int NewSkillsPerDay = 12;

    /// <summary>Creates the missing skills and returns them in due order; empty when nothing was missing.</summary>
    public async Task<IReadOnlyList<SkillState>> EnsureSeededAsync(string userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var existing = await repository.GetIdsAsync(userId, cancellationToken).ConfigureAwait(false);
        var plan = Plan(catalog.Seedable.Select(s => s.Id).Where(id => !existing.Contains(id)), now);
        if (plan.Count > 0)
        {
            await repository.CreateAsync(userId, plan, cancellationToken).ConfigureAwait(false);
        }

        return plan;
    }

    /// <summary>
    /// Shuffles by a hash of the id, so verbs and tenses mix but the order is the same on every run.
    /// The first batch is due now, each later one at the next UTC midnight. Within a batch the due times are
    /// 1 ms apart, because equal due times would come back sorted by id, i.e. grouped by verb.
    /// </summary>
    internal static IReadOnlyList<SkillState> Plan(IEnumerable<SkillId> ids, DateTimeOffset now)
    {
        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        return
        [
            .. ids
                .OrderBy(id => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id.Value))), StringComparer.Ordinal)
                .Select((id, index) =>
                {
                    var (day, position) = Math.DivRem(index, NewSkillsPerDay);
                    var batchStart = day == 0 ? now.ToUniversalTime().AddMilliseconds(-NewSkillsPerDay) : today.AddDays(day);
                    return new SkillState(id, FsrsCard.New(batchStart.AddMilliseconds(position)), Version: 0);
                }),
        ];
    }
}
