using Suwageval.Contracts.Checks;

namespace Suwageval.Contracts.Runs;

public sealed record MetricBound
{
    public required MetricStat Stat { get; init; }

    public double? Min { get; init; }

    public double? Max { get; init; }
}
