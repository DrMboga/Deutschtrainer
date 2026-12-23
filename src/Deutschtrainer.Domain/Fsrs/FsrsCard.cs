namespace Deutschtrainer.Domain.Fsrs;

/// <summary>The four possible review ratings (py-fsrs <c>Rating</c>).</summary>
public enum Rating
{
    Again = 1,
    Hard = 2,
    Good = 3,
    Easy = 4,
}

/// <summary>The learning state of a card (py-fsrs <c>State</c>).</summary>
public enum CardState
{
    Learning = 1,
    Review = 2,
    Relearning = 3,
}

/// <summary>
/// The FSRS memory state of one skill (py-fsrs <c>Card</c>, without <c>card_id</c>: the skill id identifies it).
/// All timestamps are UTC (offset zero).
/// </summary>
/// <param name="State">Current learning state.</param>
/// <param name="Step">Current (re)learning step, or <see langword="null"/> in the Review state.</param>
/// <param name="Stability">Days until retrievability drops to 90%; <see langword="null"/> before the first review.</param>
/// <param name="Difficulty">Between 1 and 10; <see langword="null"/> before the first review.</param>
/// <param name="Due">When the card is due next.</param>
/// <param name="LastReview">When the card was last reviewed, or <see langword="null"/>.</param>
public sealed record FsrsCard(
    CardState State,
    int? Step,
    double? Stability,
    double? Difficulty,
    DateTimeOffset Due,
    DateTimeOffset? LastReview)
{
    /// <summary>A new card in the Learning state at step 0, due immediately.</summary>
    public static FsrsCard New(DateTimeOffset now) => new(CardState.Learning, 0, null, null, now, null);
}

/// <summary>One past review, used to replay a card's history (py-fsrs <c>ReviewLog</c>, without ids).</summary>
public sealed record FsrsReview(Rating Rating, DateTimeOffset ReviewedAt);
