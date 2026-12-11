using System.Text.Json;
using System.Text.Json.Serialization;

namespace Suwageval.Contracts.Agents;

public sealed record MetricDefinition
{
    public required string Name { get; init; }

    public required string Description { get; init; }

    public required string Event { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Data { get; init; }

    public required string Value { get; init; }

    public required MetricUnit Unit { get; init; }

    public required MetricBetter Better { get; init; }
}
