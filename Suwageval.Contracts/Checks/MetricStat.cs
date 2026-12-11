using System.Text.Json.Serialization;

namespace Suwageval.Contracts.Checks;

[JsonConverter(typeof(CamelCaseEnumConverter<MetricStat>))]
public enum MetricStat
{
    Median,

    P90,

    Max,
}
