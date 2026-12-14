namespace Suwageval.Contracts.Runs;

public sealed record MetricValue
{
    public required string Metric { get; init; }

    public required int Index { get; init; }

    public required double Value { get; init; }
}
