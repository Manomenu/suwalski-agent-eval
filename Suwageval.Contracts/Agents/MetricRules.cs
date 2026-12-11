using System.Text.Json;
using Suwageval.AgentSdk.Agents;
using Suwageval.Contracts.Checks;

namespace Suwageval.Contracts.Agents;

public static class MetricRules
{
    public const string TurnTimeName = "turn-time";

    public static IReadOnlyList<(string Path, string Message)> Problems(IReadOnlyList<MetricDefinition>? metrics)
    {
        var problems = new List<(string Path, string Message)>();
        if (metrics is null)
        {
            return problems;
        }
        for (var i = 0; i < metrics.Count; i++)
        {
            var metric = metrics[i];
            var path = $"metrics[{i}]";
            if (!Kebab.IsValid(metric.Name))
            {
                problems.Add(($"{path}.name", $"The metric name '{metric.Name}' is not lowercase kebab-case (like 'answer-time')."));
            }
            else if (metric.Name == TurnTimeName)
            {
                problems.Add(($"{path}.name", $"The metric name '{TurnTimeName}' is Suwageval's own turn time: choose another name."));
            }
            else if (metrics.Take(i).Any(other => other.Name == metric.Name))
            {
                problems.Add(($"{path}.name", $"The metric name '{metric.Name}' is used twice: names are unique."));
            }
            if (string.IsNullOrWhiteSpace(metric.Description))
            {
                problems.Add(
                    ($"{path}.description", "A metric needs a description in plain words: the web shows it to explain the number.")
                );
            }
            if (string.IsNullOrWhiteSpace(metric.Event))
            {
                problems.Add(($"{path}.event", "A metric names the event type that carries the number."));
            }
            if (string.IsNullOrWhiteSpace(metric.Value))
            {
                problems.Add(($"{path}.value", "A metric names the property of the event's data that holds the number."));
            }
            if (metric.Data is { } data)
            {
                if (data.ValueKind != JsonValueKind.Object)
                {
                    problems.Add(($"{path}.data", "data is an object: the subset the event's data must contain."));
                }
                else if (CheckRules.HoldsJudge(data))
                {
                    problems.Add(
                        ($"{path}.data", $"'{CheckRules.JudgeKey}' is not allowed in a metric: use a $pattern or a literal value.")
                    );
                }
                else
                {
                    problems.AddRange(CheckRules.MatcherProblems(data, $"{path}.data").Select(problem => (problem.Path, problem.Message)));
                }
            }
        }
        return problems;
    }

    public static IReadOnlyList<(string Path, string Message)> ContractProblems(
        IReadOnlyList<MetricDefinition>? metrics,
        AgentContract contract
    )
    {
        ArgumentNullException.ThrowIfNull(contract);
        var problems = new List<(string Path, string Message)>();
        if (metrics is null)
        {
            return problems;
        }
        for (var i = 0; i < metrics.Count; i++)
        {
            var metric = metrics[i];
            var declared = contract.Context.Events.FirstOrDefault(candidate => candidate.Type == metric.Event);
            if (declared is null)
            {
                var known = string.Join(", ", contract.Context.Events.Select(candidate => candidate.Type));
                problems.Add(
                    (
                        $"metrics[{i}].event",
                        $"The agent does not declare the event type '{metric.Event}' in its contract (declared: {(known.Length == 0 ? "none" : known)})."
                    )
                );
            }
            else if (!IsNumber(declared.DataSchema, metric.Value, out var properties))
            {
                problems.Add(
                    (
                        $"metrics[{i}].value",
                        $"The data of event '{metric.Event}' declares no number or integer property '{metric.Value}' (its properties: {(properties.Length == 0 ? "none" : properties)})."
                    )
                );
            }
        }
        return problems;
    }

    private static bool IsNumber(JsonElement schema, string property, out string properties)
    {
        properties = "";
        if (
            schema.ValueKind != JsonValueKind.Object
            || !schema.TryGetProperty("properties", out var declared)
            || declared.ValueKind != JsonValueKind.Object
        )
        {
            return false;
        }
        properties = string.Join(", ", declared.EnumerateObject().Select(candidate => candidate.Name));
        if (!declared.TryGetProperty(property, out var definition) || !definition.TryGetProperty("type", out var type))
        {
            return false;
        }
        return type.ValueKind switch
        {
            JsonValueKind.String => type.GetString() is "number" or "integer",
            JsonValueKind.Array => type.EnumerateArray()
                .Any(entry => entry.ValueKind == JsonValueKind.String && entry.GetString() is "number" or "integer"),
            JsonValueKind.Undefined
            or JsonValueKind.Object
            or JsonValueKind.Number
            or JsonValueKind.True
            or JsonValueKind.False
            or JsonValueKind.Null => false,
            _ => false,
        };
    }
}
