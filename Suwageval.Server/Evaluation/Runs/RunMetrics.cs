using Suwageval.AgentSdk.Conversations;
using Suwageval.Contracts.Agents;
using Suwageval.Contracts.Runs;
using Suwageval.Server.Verdicts;

namespace Suwageval.Server.Evaluation.Runs;

internal static class RunMetrics
{
    public const string TurnTimeName = MetricRules.TurnTimeName;

    private const string TurnTimeDescription =
        "How long the agent took to answer each turn, measured by Suwageval from sending the turn to getting the answer.";

    public static IReadOnlyList<MetricValue> SampleValues(IReadOnlyList<MetricDefinition> metrics, IReadOnlyList<ConversationItem> output)
    {
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(output);
        return
        [
            .. metrics.SelectMany(metric =>
                MetricValues
                    .Of(metric, output)
                    .Select(value => new MetricValue
                    {
                        Metric = metric.Name,
                        Index = value.Index,
                        Value = value.Value,
                    })
            ),
        ];
    }

    public static IReadOnlyList<RunMetric> Figures(
        IReadOnlyList<MetricDefinition> metrics,
        IEnumerable<MetricValue> pooled,
        IReadOnlyCollection<int> turnDurationsMs
    )
    {
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(pooled);
        ArgumentNullException.ThrowIfNull(turnDurationsMs);
        var valuesOf = pooled.ToLookup(value => value.Metric, value => value.Value);
        return
        [
            .. metrics.Select(metric =>
                Figure(metric.Name, metric.Description, metric.Unit, MetricSource.Agent, [.. valuesOf[metric.Name]])
            ),
            Figure(
                TurnTimeName,
                TurnTimeDescription,
                MetricUnit.Ms,
                MetricSource.Suwageval,
                [.. turnDurationsMs.Select(value => (double)value)]
            ),
        ];
    }

    public static IReadOnlyList<MetricPoint> Points(IReadOnlyList<RunMetric> figures) =>
        [
            .. figures.Select(figure => new MetricPoint
            {
                Name = figure.Name,
                Unit = figure.Unit,
                Count = figure.Count,
                Median = figure.Median,
                P90 = figure.P90,
            }),
        ];

    private static RunMetric Figure(string name, string description, MetricUnit unit, MetricSource source, List<double> values) =>
        new()
        {
            Name = name,
            Description = description,
            Unit = unit,
            Source = source,
            Values = values,
            Count = values.Count,
            Median = Quantiles.Median(values),
            P90 = Quantiles.P90(values),
        };
}
