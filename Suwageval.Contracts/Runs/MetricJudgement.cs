using Suwageval.Contracts.Agents;
using Suwageval.Contracts.Checks;

namespace Suwageval.Contracts.Runs;

public sealed record MetricJudgement
{
    public required MetricUnit Unit { get; init; }

    public required MetricStat Stat { get; init; }

    public double? Min { get; init; }

    public double? Max { get; init; }

    public required IReadOnlyList<double> Values { get; init; }

    public double? Statistic { get; init; }
}
