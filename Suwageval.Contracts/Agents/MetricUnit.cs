using System.Text.Json.Serialization;

namespace Suwageval.Contracts.Agents;

[JsonConverter(typeof(CamelCaseEnumConverter<MetricUnit>))]
public enum MetricUnit
{
    Ms,

    Count,
}
