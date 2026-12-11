using System.Globalization;
using Suwageval.Contracts.Agents;
using Suwageval.Contracts.Runs;

namespace Suwageval.Cli.Output;

internal static class MetricText
{
    public static string Figure(MetricUnit unit, double? value) =>
        unit == MetricUnit.Ms ? TurnTime.Format(value)
        : value is { } number ? string.Create(CultureInfo.InvariantCulture, $"{number:0.##}")
        : "-";

    public static string Line(RunMetric metric)
    {
        ArgumentNullException.ThrowIfNull(metric);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{metric.Name}: {metric.Count} {(metric.Count == 1 ? "value" : "values")}, median {Figure(metric.Unit, metric.Median)}, p90 {Figure(metric.Unit, metric.P90)}"
        );
    }

    public static IEnumerable<string> Lines(RunResults results)
    {
        ArgumentNullException.ThrowIfNull(results);
        return results.Metrics.Where(metric => metric.Source == MetricSource.Agent).Select(Line);
    }

    public static string Inline(IEnumerable<MetricPoint> points) =>
        string.Concat(
            points
                .Where(point => point.Name != MetricRules.TurnTimeName)
                .Select(point =>
                    $"  {point.Name} median {Figure(point.Unit, point.Median)}{Change(point.Unit, point.MedianChange)} p90 {Figure(point.Unit, point.P90)}{Change(point.Unit, point.P90Change)}"
                )
        );

    private static string Change(MetricUnit unit, MetricChange? change) =>
        change is not { } value ? ""
        : unit == MetricUnit.Ms ? string.Create(CultureInfo.InvariantCulture, $" {value.Delta / 1000:+0.0;-0.0;0.0}s {Word(value.Trend)}")
        : string.Create(CultureInfo.InvariantCulture, $" {value.Delta:+0.##;-0.##;0} {Word(value.Trend)}");

    private static string Word(Trend trend) =>
        trend switch
        {
            Trend.Better => "better",
            Trend.Worse => "worse",
            Trend.Same => "unchanged",
            _ => "",
        };
}
