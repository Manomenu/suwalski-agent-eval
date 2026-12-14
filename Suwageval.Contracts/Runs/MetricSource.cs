using System.Text.Json.Serialization;

namespace Suwageval.Contracts.Runs;

[JsonConverter(typeof(CamelCaseEnumConverter<MetricSource>))]
public enum MetricSource
{
    Agent,
    Suwageval,
}
