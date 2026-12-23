using System.Globalization;
using System.Text.Json;
using Deutschtrainer.Domain.Fsrs;

namespace Deutschtrainer.Domain.UnitTests.Fsrs;

/// <summary>
/// Replays the review sequences in <c>fsrs-golden-vectors.json</c> (produced by the pinned py-fsrs, see
/// <c>tools/fsrs-golden</c>) and asserts that the port reproduces every resulting card (ADR-0012).
/// </summary>
public sealed class FsrsGoldenVectorTests
{
    private const double Tolerance = 1e-9;
    private const string ExpectedPyFsrsVersion = "6.3.4";

    private static readonly Lazy<JsonDocument> Vectors = new(() =>
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fsrs", "fsrs-golden-vectors.json");
        Assert.True(File.Exists(path), $"Golden vectors missing at {path}. Generate them with tools/fsrs-golden (README.md).");
        return JsonDocument.Parse(File.ReadAllText(path));
    });

    public static TheoryData<string> ConfigNames()
    {
        var names = new TheoryData<string>();
        foreach (var config in Vectors.Value.RootElement.GetProperty("configs").EnumerateArray())
        {
            names.Add(config.GetProperty("name").GetString()!);
        }

        return names;
    }

    [Fact]
    public void Vectors_come_from_the_pinned_py_fsrs_version()
    {
        Assert.Equal(ExpectedPyFsrsVersion, Vectors.Value.RootElement.GetProperty("pyFsrsVersion").GetString());
    }

    [Theory]
    [MemberData(nameof(ConfigNames))]
    public void Port_reproduces_py_fsrs(string configName)
    {
        var config = Vectors.Value.RootElement.GetProperty("configs").EnumerateArray()
            .Single(c => c.GetProperty("name").GetString() == configName);
        var scheduler = new FsrsScheduler(new FsrsOptions
        {
            Parameters = [.. config.GetProperty("parameters").EnumerateArray().Select(p => p.GetDouble())],
            DesiredRetention = config.GetProperty("desiredRetention").GetDouble(),
            LearningSteps = Seconds(config.GetProperty("learningStepsSeconds")),
            RelearningSteps = Seconds(config.GetProperty("relearningStepsSeconds")),
            MaximumInterval = config.GetProperty("maximumInterval").GetInt32(),
            EnableFuzzing = false,
        });

        var checkedSteps = 0;
        foreach (var sequence in config.GetProperty("sequences").EnumerateArray())
        {
            var card = FsrsCard.New(Time(sequence.GetProperty("start")));
            var index = 0;
            foreach (var step in sequence.GetProperty("steps").EnumerateArray())
            {
                var at = Time(step.GetProperty("reviewedAt"));
                var where = $"{configName}, step {index}";

                Assert.True(
                    Math.Abs(step.GetProperty("retrievabilityBefore").GetDouble() - scheduler.GetRetrievability(card, at)) <= Tolerance,
                    $"retrievability differs at {where}");

                card = scheduler.Review(card, (Rating)step.GetProperty("rating").GetInt32(), at);

                Assert.Equal((CardState)step.GetProperty("state").GetInt32(), card.State);
                Assert.Equal(step.GetProperty("step").ValueKind == JsonValueKind.Null ? null : step.GetProperty("step").GetInt32(), card.Step);
                Assert.True(Math.Abs(step.GetProperty("stability").GetDouble() - card.Stability!.Value) <= Tolerance, $"stability differs at {where}");
                Assert.True(Math.Abs(step.GetProperty("difficulty").GetDouble() - card.Difficulty!.Value) <= Tolerance, $"difficulty differs at {where}");
                Assert.Equal(Time(step.GetProperty("due")), card.Due);
                index++;
                checkedSteps++;
            }
        }

        Assert.True(checkedSteps > 0, $"No steps in config {configName}");
    }

    private static TimeSpan[] Seconds(JsonElement array) =>
        [.. array.EnumerateArray().Select(s => TimeSpan.FromSeconds(s.GetInt32()))];

    private static DateTimeOffset Time(JsonElement value) =>
        DateTimeOffset.Parse(value.GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
}
