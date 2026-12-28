using System.Globalization;
using Amazon.DynamoDBv2.Model;
using Deutschtrainer.Application.Reviews;
using Deutschtrainer.Domain.Fsrs;
using Deutschtrainer.Domain.Skills;

namespace Deutschtrainer.Infrastructure.Dynamo;

/// <summary>Keys and item mapping of the single table (SPEC §4.2).</summary>
internal static class SkillItems
{
    public const string Pk = "PK";
    public const string Sk = "SK";
    public const string DueIndex = "GSI1";
    public const string DueIndexPk = "GSI1PK";
    public const string DueIndexSk = "GSI1SK";
    public const string Fsrs = "fsrs";
    public const string Version = "version";
    public const string SkillPrefix = "SKILL#";

    public static AttributeValue UserPk(string userId) => S($"USER#{userId}");

    public static AttributeValue SkillSk(SkillId id) => S(SkillPrefix + id.Value);

    public static AttributeValue DuePk(string userId) => S($"USER#{userId}#DUE");

    public static AttributeValue DueSk(SkillState skill) => S($"{Iso(skill.Card.Due)}#{skill.Id.Value}");

    /// <summary>Exclusive upper bound for "due ≤ now": '$' is the character right after the '#' separator.</summary>
    public static AttributeValue DueUpperBound(DateTimeOffset now) => S($"{Iso(now)}$");

    public static Dictionary<string, AttributeValue> Key(string userId, SkillId id) =>
        new() { [Pk] = UserPk(userId), [Sk] = SkillSk(id) };

    public static Dictionary<string, AttributeValue> ToItem(string userId, SkillState skill) => new()
    {
        [Pk] = UserPk(userId),
        [Sk] = SkillSk(skill.Id),
        [DueIndexPk] = DuePk(userId),
        [DueIndexSk] = DueSk(skill),
        [Fsrs] = ToFsrsMap(skill.Card),
        [Version] = N(skill.Version),
    };

    public static AttributeValue ToFsrsMap(FsrsCard card)
    {
        var map = new Dictionary<string, AttributeValue>
        {
            ["state"] = S(card.State.ToString()),
            ["due"] = S(Iso(card.Due)),
        };
        // Attributes without a value are left out.
        if (card.Step is { } step) { map["step"] = N(step); }
        if (card.Stability is { } stability) { map["stability"] = N(stability); }
        if (card.Difficulty is { } difficulty) { map["difficulty"] = N(difficulty); }
        if (card.LastReview is { } lastReview) { map["lastReview"] = S(Iso(lastReview)); }
        return new AttributeValue { M = map };
    }

    public static SkillState FromItem(Dictionary<string, AttributeValue> item)
    {
        var fsrs = item[Fsrs].M;
        var card = new FsrsCard(
            Enum.Parse<CardState>(fsrs["state"].S),
            fsrs.TryGetValue("step", out var step) ? int.Parse(step.N, CultureInfo.InvariantCulture) : null,
            fsrs.TryGetValue("stability", out var stability) ? double.Parse(stability.N, CultureInfo.InvariantCulture) : null,
            fsrs.TryGetValue("difficulty", out var difficulty) ? double.Parse(difficulty.N, CultureInfo.InvariantCulture) : null,
            Time(fsrs["due"].S),
            fsrs.TryGetValue("lastReview", out var lastReview) ? Time(lastReview.S) : null);
        return new SkillState(IdFromSk(item[Sk].S), card, int.Parse(item[Version].N, CultureInfo.InvariantCulture));
    }

    public static SkillId IdFromSk(string sk) => SkillId.Parse(sk[SkillPrefix.Length..]);

    public static Dictionary<string, AttributeValue> ToItem(string userId, ReviewLogEntry log) => new()
    {
        [Pk] = UserPk(userId),
        [Sk] = S($"REV#{Iso(log.ReviewedAt)}#{log.SkillId.Value}"),
        ["rating"] = N((int)log.Rating),
        ["correct"] = new AttributeValue { BOOL = log.Correct },
        ["latencyMs"] = N((long)log.Latency.TotalMilliseconds),
        ["channel"] = S(log.Channel == ReviewChannel.Pwa ? "pwa" : "telegram"),
    };

    public static AttributeValue S(string value) => new() { S = value };

    public static AttributeValue N(IFormattable value) => new() { N = value.ToString(null, CultureInfo.InvariantCulture) };

    /// <summary>UTC with a fixed number of digits, so that string order is time order.</summary>
    private static string Iso(DateTimeOffset time) => time.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset Time(string iso) =>
        DateTimeOffset.Parse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
}
