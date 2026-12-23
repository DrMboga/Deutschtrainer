namespace Deutschtrainer.Domain.Fsrs;

/// <summary>Scheduler settings (the py-fsrs <c>Scheduler</c> constructor arguments).</summary>
public sealed record FsrsOptions
{
    /// <summary>FSRS-6 default model weights (21 parameters), py-fsrs 6.3.4.</summary>
    public static readonly IReadOnlyList<double> DefaultParameters =
    [
        0.212, 1.2931, 2.3065, 8.2956, 6.4133, 0.8334, 3.0194, 0.001, 1.8722, 0.1666, 0.796,
        1.4835, 0.0614, 0.2629, 1.6483, 0.6014, 1.8729, 0.5425, 0.0912, 0.0658, 0.1542,
    ];

    public static FsrsOptions Default { get; } = new();

    public IReadOnlyList<double> Parameters { get; init; } = DefaultParameters;

    /// <summary>Target probability of recall when a card comes due.</summary>
    public double DesiredRetention { get; init; } = 0.9;

    public IReadOnlyList<TimeSpan> LearningSteps { get; init; } = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10)];

    public IReadOnlyList<TimeSpan> RelearningSteps { get; init; } = [TimeSpan.FromMinutes(10)];

    /// <summary>Upper bound for a Review-state interval, in days.</summary>
    public int MaximumInterval { get; init; } = 36500;

    /// <summary>Spread Review-state intervals randomly so cards learned together don't stay together.</summary>
    public bool EnableFuzzing { get; init; } = true;
}
