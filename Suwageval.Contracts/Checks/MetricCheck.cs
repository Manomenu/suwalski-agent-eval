namespace Suwageval.Contracts.Checks;

public sealed record MetricCheck : CheckInput
{
    public required string Metric { get; init; }

    public required MetricStat Stat { get; init; }

    public double? Min { get; init; }

    public double? Max { get; init; }
}
