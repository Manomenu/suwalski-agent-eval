using Suwageval.Contracts.Checks;

namespace Suwageval.Server.Verdicts;

internal static class Quantiles
{
    public static double? Median(IReadOnlyCollection<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            return null;
        }
        var sorted = values.Order().ToList();
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2.0;
    }

    public static double? P90(IReadOnlyCollection<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.Count == 0 ? null : values.Order().ElementAt((((9 * values.Count) + 9) / 10) - 1);
    }

    public static double? Of(MetricStat stat, IReadOnlyCollection<double> values) =>
        stat switch
        {
            MetricStat.Median => Median(values),
            MetricStat.P90 => P90(values),
            MetricStat.Max => values.Count == 0 ? null : values.Max(),
            _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, "Unknown statistic."),
        };
}
