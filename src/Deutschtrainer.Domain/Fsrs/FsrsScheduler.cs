using System.Globalization;

namespace Deutschtrainer.Domain.Fsrs;

/// <summary>
/// The FSRS-6 spaced-repetition scheduler: a line-by-line port of <c>fsrs/scheduler.py</c> from
/// py-fsrs <b>6.3.4</b> (https://github.com/open-spaced-repetition/py-fsrs/tree/v6.3.4), without the optimizer.
/// See ADR-0012. When upgrading, diff the upstream file against that tag and regenerate the golden vectors
/// (<c>tools/fsrs-golden</c>).
/// </summary>
/// <remarks>
/// Faithfulness notes: Python's <c>round</c> and <see cref="Math.Round(double)"/> both round half to even;
/// <c>timedelta.days</c> is floor division, mirrored by <see cref="WholeDays"/>; <c>math.e ** x</c> is kept as
/// <see cref="Math.Pow"/> rather than <see cref="Math.Exp"/> so the floating-point results match.
/// </remarks>
public sealed class FsrsScheduler
{
    public const double StabilityMin = 0.001;
    public const double MinDifficulty = 1.0;
    public const double MaxDifficulty = 10.0;
    private const double InitialStabilityMax = 100.0;

    private static readonly double[] LowerBounds =
    [
        StabilityMin, StabilityMin, StabilityMin, StabilityMin, 1.0, 0.001, 0.001, 0.001, 0.0, 0.0, 0.001,
        0.001, 0.001, 0.001, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 0.1,
    ];

    private static readonly double[] UpperBounds =
    [
        InitialStabilityMax, InitialStabilityMax, InitialStabilityMax, InitialStabilityMax, 10.0, 4.0, 4.0, 0.75,
        4.5, 0.8, 3.5, 5.0, 0.25, 0.9, 4.0, 1.0, 6.0, 2.0, 2.0, 0.8, 0.8,
    ];

    private static readonly (double Start, double End, double Factor)[] FuzzRanges =
    [
        (2.5, 7.0, 0.15),
        (7.0, 20.0, 0.1),
        (20.0, double.PositiveInfinity, 0.05),
    ];

    private readonly double[] _w;
    private readonly double _decay;
    private readonly double _factor;
    private readonly Func<double> _random;

    /// <param name="options">Scheduler settings; <see cref="FsrsOptions.Default"/> when omitted.</param>
    /// <param name="random">Uniform source in [0, 1) for fuzzing; injectable for tests.</param>
    public FsrsScheduler(FsrsOptions? options = null, Func<double>? random = null)
    {
        Options = options ?? FsrsOptions.Default;
        ValidateParameters(Options.Parameters);

        _w = [.. Options.Parameters];
        _decay = -_w[20];
        _factor = Math.Pow(0.9, 1 / _decay) - 1;
        _random = random ?? Random.Shared.NextDouble;
    }

    public FsrsOptions Options { get; }

    /// <summary>Predicted probability of recalling the card at <paramref name="now"/>.</summary>
    public double GetRetrievability(FsrsCard card, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(card);

        if (card.LastReview is not { } lastReview || card.Stability is not { } stability)
        {
            return 0;
        }

        var elapsedDays = Math.Max(0, WholeDays(now - lastReview));
        return Math.Pow(1 + (_factor * elapsedDays / stability), _decay);
    }

    /// <summary>Reviews <paramref name="card"/> with <paramref name="rating"/> at <paramref name="reviewedAt"/> (UTC).</summary>
    /// <returns>The updated card; the input is not modified.</returns>
    /// <exception cref="ArgumentException"><paramref name="reviewedAt"/> has a non-zero UTC offset.</exception>
    public FsrsCard Review(FsrsCard card, Rating rating, DateTimeOffset reviewedAt)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (reviewedAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("The review time must be UTC (offset zero).", nameof(reviewedAt));
        }

        if (!Enum.IsDefined(rating))
        {
            throw new ArgumentOutOfRangeException(nameof(rating), rating, "Unknown rating.");
        }

        int? daysSinceLastReview = card.LastReview is { } last ? WholeDays(reviewedAt - last) : null;
        var sameDay = daysSinceLastReview is < 1;

        var state = card.State;
        var step = card.Step;
        double stability;
        double difficulty;
        TimeSpan nextInterval;

        switch (card.State)
        {
            case CardState.Learning:
            {
                var currentStep = step ?? throw new InvalidOperationException("A Learning card must have a step.");

                if (card.Stability is not { } s || card.Difficulty is not { } d)
                {
                    stability = InitialStability(rating);
                    difficulty = InitialDifficulty(rating, clamp: true);
                }
                else if (sameDay)
                {
                    stability = ShortTermStability(s, rating);
                    difficulty = NextDifficulty(d, rating);
                }
                else
                {
                    stability = NextStability(d, s, GetRetrievability(card, reviewedAt), rating);
                    difficulty = NextDifficulty(d, rating);
                }

                (state, step, nextInterval) = NextStep(Options.LearningSteps, currentStep, rating, stability, CardState.Learning);
                break;
            }

            case CardState.Review:
            {
                var s = card.Stability ?? throw new InvalidOperationException("A Review card must have a stability.");
                var d = card.Difficulty ?? throw new InvalidOperationException("A Review card must have a difficulty.");

                stability = sameDay
                    ? ShortTermStability(s, rating)
                    : NextStability(d, s, GetRetrievability(card, reviewedAt), rating);
                difficulty = NextDifficulty(d, rating);

                if (rating == Rating.Again && Options.RelearningSteps.Count > 0)
                {
                    state = CardState.Relearning;
                    step = 0;
                    nextInterval = Options.RelearningSteps[0];
                }
                else
                {
                    nextInterval = TimeSpan.FromDays(NextInterval(stability));
                }

                break;
            }

            case CardState.Relearning:
            {
                var s = card.Stability ?? throw new InvalidOperationException("A Relearning card must have a stability.");
                var d = card.Difficulty ?? throw new InvalidOperationException("A Relearning card must have a difficulty.");
                var currentStep = step ?? throw new InvalidOperationException("A Relearning card must have a step.");

                stability = sameDay
                    ? ShortTermStability(s, rating)
                    : NextStability(d, s, GetRetrievability(card, reviewedAt), rating);
                difficulty = NextDifficulty(d, rating);

                (state, step, nextInterval) = NextStep(Options.RelearningSteps, currentStep, rating, stability, CardState.Relearning);
                break;
            }

            default:
                throw new ArgumentException($"Unknown card state: {card.State}", nameof(card));
        }

        if (Options.EnableFuzzing && state == CardState.Review)
        {
            nextInterval = GetFuzzedInterval(nextInterval);
        }

        return new FsrsCard(state, step, stability, difficulty, reviewedAt + nextInterval, reviewedAt);
    }

    /// <summary>Replays <paramref name="reviews"/> (any order) on a fresh card due at <paramref name="due"/>.</summary>
    public FsrsCard Reschedule(DateTimeOffset due, IEnumerable<FsrsReview> reviews)
    {
        ArgumentNullException.ThrowIfNull(reviews);

        var card = FsrsCard.New(due);
        foreach (var review in reviews.OrderBy(r => r.ReviewedAt))
        {
            card = Review(card, review.Rating, review.ReviewedAt);
        }

        return card;
    }

    /// <summary>
    /// Step logic shared by the Learning and Relearning states (identical in py-fsrs apart from the step list).
    /// </summary>
    private (CardState State, int? Step, TimeSpan Interval) NextStep(
        IReadOnlyList<TimeSpan> steps, int step, Rating rating, double stability, CardState current)
    {
        // A card scheduled earlier with more steps than this scheduler has graduates on any passing rating.
        if (steps.Count == 0 || (step >= steps.Count && rating != Rating.Again))
        {
            return Graduate(stability);
        }

        return rating switch
        {
            Rating.Again => (current, 0, steps[0]),
            Rating.Hard when step == 0 && steps.Count == 1 => (current, step, steps[0] * 1.5),
            Rating.Hard when step == 0 => (current, step, (steps[0] + steps[1]) / 2.0),
            Rating.Hard => (current, step, steps[step]),
            Rating.Good when step + 1 == steps.Count => Graduate(stability),
            Rating.Good => (current, step + 1, steps[step + 1]),
            _ => Graduate(stability), // Easy
        };
    }

    private (CardState, int?, TimeSpan) Graduate(double stability) =>
        (CardState.Review, null, TimeSpan.FromDays(NextInterval(stability)));

    private static void ValidateParameters(IReadOnlyList<double> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.Count != LowerBounds.Length)
        {
            throw new ArgumentException($"Expected {LowerBounds.Length} parameters, got {parameters.Count}.", nameof(parameters));
        }

        var errors = new List<string>();
        for (var i = 0; i < parameters.Count; i++)
        {
            if (!(LowerBounds[i] <= parameters[i] && parameters[i] <= UpperBounds[i]))
            {
                errors.Add(string.Create(CultureInfo.InvariantCulture,
                    $"parameters[{i}] = {parameters[i]} is out of bounds: ({LowerBounds[i]}, {UpperBounds[i]})"));
            }
        }

        if (errors.Count > 0)
        {
            throw new ArgumentException("One or more parameters are out of bounds:\n" + string.Join('\n', errors), nameof(parameters));
        }
    }

    /// <summary>Python <c>timedelta.days</c>: whole days, floored (so -1 second is -1 day).</summary>
    internal static int WholeDays(TimeSpan span)
    {
        var days = Math.DivRem(span.Ticks, TimeSpan.TicksPerDay, out var remainder);
        return (int)(remainder < 0 ? days - 1 : days);
    }

    private static double ClampDifficulty(double difficulty) => Math.Min(Math.Max(difficulty, MinDifficulty), MaxDifficulty);

    private static double ClampStability(double stability) => Math.Max(stability, StabilityMin);

    private double InitialStability(Rating rating) => ClampStability(_w[(int)rating - 1]);

    private double InitialDifficulty(Rating rating, bool clamp)
    {
        var initial = _w[4] - Math.Pow(Math.E, _w[5] * ((int)rating - 1)) + 1;
        return clamp ? ClampDifficulty(initial) : initial;
    }

    internal int NextInterval(double stability)
    {
        var interval = stability / _factor * (Math.Pow(Options.DesiredRetention, 1 / _decay) - 1);
        var days = (int)Math.Round(interval); // intervals are full days
        return Math.Min(Math.Max(days, 1), Options.MaximumInterval);
    }

    private double ShortTermStability(double stability, Rating rating)
    {
        var increase = Math.Pow(Math.E, _w[17] * ((int)rating - 3 + _w[18])) * Math.Pow(stability, -_w[19]);
        if (rating != Rating.Again)
        {
            increase = Math.Max(increase, 1.0);
        }

        return ClampStability(stability * increase);
    }

    private double NextDifficulty(double difficulty, Rating rating)
    {
        var target = InitialDifficulty(Rating.Easy, clamp: false);
        var delta = -(_w[6] * ((int)rating - 3));
        var damped = difficulty + ((10.0 - difficulty) * delta / 9.0); // linear damping
        var next = (_w[7] * target) + ((1 - _w[7]) * damped);           // mean reversion
        return ClampDifficulty(next);
    }

    private double NextStability(double difficulty, double stability, double retrievability, Rating rating)
    {
        var next = rating == Rating.Again
            ? NextForgetStability(difficulty, stability, retrievability)
            : NextRecallStability(difficulty, stability, retrievability, rating);
        return ClampStability(next);
    }

    private double NextForgetStability(double difficulty, double stability, double retrievability)
    {
        var longTerm = _w[11]
            * Math.Pow(difficulty, -_w[12])
            * (Math.Pow(stability + 1, _w[13]) - 1)
            * Math.Pow(Math.E, (1 - retrievability) * _w[14]);
        var shortTerm = stability / Math.Pow(Math.E, _w[17] * _w[18]);
        return Math.Min(longTerm, shortTerm);
    }

    private double NextRecallStability(double difficulty, double stability, double retrievability, Rating rating)
    {
        var hardPenalty = rating == Rating.Hard ? _w[15] : 1;
        var easyBonus = rating == Rating.Easy ? _w[16] : 1;

        return stability * (1
            + (Math.Pow(Math.E, _w[8])
               * (11 - difficulty)
               * Math.Pow(stability, -_w[9])
               * (Math.Pow(Math.E, (1 - retrievability) * _w[10]) - 1)
               * hardPenalty
               * easyBonus));
    }

    internal TimeSpan GetFuzzedInterval(TimeSpan interval)
    {
        var intervalDays = WholeDays(interval);
        if (intervalDays < 2.5)
        {
            return interval; // fuzz is not applied to intervals shorter than 2.5 days
        }

        var delta = 1.0;
        foreach (var (start, end, factor) in FuzzRanges)
        {
            delta += factor * Math.Max(Math.Min(intervalDays, end) - start, 0.0);
        }

        var minIvl = (int)Math.Round(intervalDays - delta);
        var maxIvl = (int)Math.Round(intervalDays + delta);
        minIvl = Math.Max(2, minIvl);
        maxIvl = Math.Min(maxIvl, Options.MaximumInterval);
        minIvl = Math.Min(minIvl, maxIvl);

        // random in [0, 1): flooring gives each whole day from minIvl to maxIvl an equal chance.
        var fuzzed = (_random() * (maxIvl - minIvl + 1)) + minIvl;
        var fuzzedDays = Math.Min((int)Math.Floor(fuzzed), Options.MaximumInterval);
        return TimeSpan.FromDays(fuzzedDays);
    }
}
