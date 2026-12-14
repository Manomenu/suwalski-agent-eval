using Suwageval.Contracts.Agents;

namespace Suwageval.Contracts.Runs;

public sealed record RunMetric
{
    public required string Name { get; init; }

    public required string Description { get; init; }

    public required MetricUnit Unit { get; init; }

    public required MetricBetter Better { get; init; }

    public required MetricSource Source { get; init; }

    public required IReadOnlyList<double> Values { get; init; }

    public required int Count { get; init; }

    public double? Median { get; init; }

    public double? P90 { get; init; }
}
