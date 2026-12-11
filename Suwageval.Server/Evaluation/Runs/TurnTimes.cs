using Suwageval.Contracts.Runs;
using Suwageval.Server.Verdicts;

namespace Suwageval.Server.Evaluation.Runs;

internal static class TurnTimes
{
    public static List<int> Durations(IEnumerable<ScenarioRunResult> scenarios) =>
        [.. scenarios.SelectMany(scenario => scenario.Samples).SelectMany(TurnDurations)];

    private static IEnumerable<int> TurnDurations(SampleResult sample) =>
        sample.DurationMs is not { } duration ? [] : sample.TurnDurationsMs ?? [duration];

    public static double? Median(IReadOnlyCollection<int> values) => Quantiles.Median([.. values.Select(value => (double)value)]);

    public static double? P90(IReadOnlyCollection<int> values) => Quantiles.P90([.. values.Select(value => (double)value)]);

    public static double? P95(IReadOnlyCollection<int> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.Count == 0 ? null : values.Order().ElementAt(Math.Max(1, (int)Math.Ceiling(0.95 * values.Count)) - 1);
    }
}
