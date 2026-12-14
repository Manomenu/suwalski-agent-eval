using Suwageval.Contracts.Checks;
using Suwageval.Server.Verdicts;

namespace Suwageval.Server.Tests.Verdicts;

public sealed class QuantilesTests
{
    [Theory]
    [Trait("criterion", "AC-agent-metrics-2")]
    [InlineData(new double[] { 7 }, 7, 7)]
    [InlineData(new double[] { 3, 1 }, 2, 3)]
    [InlineData(new double[] { 4, 1, 3, 2 }, 2.5, 4)]
    [InlineData(new double[] { 7, 1, 10, 4, 2, 9, 5, 3, 8, 6 }, 5.5, 9)]
    [InlineData(new double[] { 11, 7, 1, 10, 4, 2, 9, 5, 3, 8, 6 }, 6, 10)]
    public void Median_averages_the_two_middle_values_and_p90_is_the_nearest_rank(double[] values, double median, double p90)
    {
        Assert.Equal(median, Quantiles.Median(values));
        Assert.Equal(p90, Quantiles.P90(values));
        Assert.Equal(median, Quantiles.Of(MetricStat.Median, values));
        Assert.Equal(p90, Quantiles.Of(MetricStat.P90, values));
        Assert.Equal(values.Max(), Quantiles.Of(MetricStat.Max, values));
    }

    [Fact]
    [Trait("criterion", "AC-agent-metrics-2")]
    public void No_values_have_no_statistic()
    {
        Assert.Null(Quantiles.Median([]));
        Assert.Null(Quantiles.P90([]));
    }
}
