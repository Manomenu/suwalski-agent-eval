using System.Text.Json.Serialization;

namespace Suwageval.Contracts.Agents;

[JsonConverter(typeof(CamelCaseEnumConverter<MetricBetter>))]
public enum MetricBetter
{
    Lower,

    Higher,
}
