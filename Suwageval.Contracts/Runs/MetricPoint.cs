using Suwageval.Contracts.Agents;

namespace Suwageval.Contracts.Runs;

public sealed record MetricPoint
{
    public required string Name { get; init; }

    public required string Description { get; init; }

    public required MetricUnit Unit { get; init; }

    public required MetricBetter Better { get; init; }

    public required int Count { get; init; }

    public double? Median { get; init; }

    public double? P90 { get; init; }

    public MetricChange? MedianChange { get; init; }

    public MetricChange? P90Change { get; init; }

    public IReadOnlyList<MetricBound> Bounds { get; init; } = [];
}
