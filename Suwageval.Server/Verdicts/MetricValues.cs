using System.Text.Json;
using Suwageval.AgentSdk.Conversations;
using Suwageval.Contracts.Agents;

namespace Suwageval.Server.Verdicts;

internal static class MetricValues
{
    public static IReadOnlyList<(int Index, double Value)> Of(MetricDefinition metric, IReadOnlyList<ConversationItem> items)
    {
        ArgumentNullException.ThrowIfNull(metric);
        ArgumentNullException.ThrowIfNull(items);
        var values = new List<(int, double)>();
        for (var i = 0; i < items.Count; i++)
        {
            if (
                items[i] is Event { Data: { ValueKind: JsonValueKind.Object } data } emitted
                && emitted.Type == metric.Event
                && (metric.Data is not { } subset || JsonSubset.Contains(data, subset))
                && data.TryGetProperty(metric.Value, out var number)
                && number.ValueKind == JsonValueKind.Number
            )
            {
                values.Add((i, number.GetDouble()));
            }
        }
        return values;
    }
}
