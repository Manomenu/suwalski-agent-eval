using System.Text.Json;
using System.Text.RegularExpressions;
using Suwageval.Contracts.Samples;

namespace Suwageval.Contracts.Checks;

public static class CheckRules
{
    public const string JudgeKey = "$judge";

    private const string PatternKey = "$pattern";
    private const string Description = "description";
    private const string Examples = "examples";
    private const int MostMessagesCounted = 1000;
    private const int MostEventsCounted = 1000;
    private static readonly TimeSpan PatternTimeout = TimeSpan.FromSeconds(1);

    public static IReadOnlyList<CheckProblem> Problems(CheckInput check, string path)
    {
        ArgumentNullException.ThrowIfNull(check);
        var problems = new List<CheckProblem>();
        if (!Kebab.IsValid(check.Key))
        {
            problems.Add(
                new CheckProblem($"{path}.key", $"The check key '{check.Key}' is not lowercase kebab-case (like 'refund-happy-path').")
            );
        }
        if (check.PassThreshold is <= 0 or > 1 || double.IsNaN(check.PassThreshold))
        {
            problems.Add(new CheckProblem($"{path}.passThreshold", "passThreshold is above 0 and at most 1."));
        }
        if (SampleRules.Problem(check.Samples, $"{path}.samples") is { } samplesProblem)
        {
            problems.Add(new CheckProblem($"{path}.samples", samplesProblem));
        }

        switch (check)
        {
            case ToolCalledCheck called:
                AddMatcherProblems(problems, called.Args, $"{path}.args");
                AddMatcherProblems(problems, called.Result, $"{path}.result");
                break;
            case ToolNotCalledCheck:
                break;
            case EventCheck emitted:
                AddMatcherProblems(problems, emitted.Data, $"{path}.data");
                AddEventProblems(problems, emitted, path);
                break;
            case EventNotEmittedCheck notEmitted:
                AddMatcherProblems(problems, notEmitted.Data, $"{path}.data");
                if (notEmitted.Data is { } data && HoldsJudge(data))
                {
                    problems.Add(
                        new CheckProblem(
                            $"{path}.data",
                            $"'{JudgeKey}' is not allowed in an event-not-emitted check; use a $pattern, or a literal value."
                        )
                    );
                }
                break;
            case CitedCheck cited:
                AddCitedProblems(problems, cited, path);
                break;
            case TextCheck text:
                AddTextProblems(problems, text, path);
                break;
            case MessageCountCheck count:
                AddMessageCountProblems(problems, count, path);
                break;
            case MetricCheck metric:
                AddMetricProblems(problems, metric, path);
                break;
            case JudgeCheck judge:
                if (string.IsNullOrWhiteSpace(judge.Criteria))
                {
                    problems.Add(
                        new CheckProblem($"{path}.criteria", "A judge check needs 'criteria': what the agent's output must satisfy.")
                    );
                }
                break;
            default:
                throw new ArgumentException($"No rules for {check.GetType().Name}.", nameof(check));
        }
        AddDuringProblems(problems, check, path);
        return problems;
    }

    public static ToolReference? NamedTool(CheckInput check) =>
        check switch
        {
            ToolCalledCheck called => new ToolReference(called.Tool, called.By),
            ToolNotCalledCheck notCalled => new ToolReference(notCalled.Tool, notCalled.By),
            _ => null,
        };

    public static string? NamedEvent(CheckInput check) =>
        check switch
        {
            EventCheck emitted => emitted.Event,
            EventNotEmittedCheck notEmitted => notEmitted.Event,
            _ => null,
        };

    public static IEnumerable<(string Path, string Name)> Anchors(CheckInput check)
    {
        ArgumentNullException.ThrowIfNull(check);
        if (check.Where?.After is { } after)
        {
            yield return ("where.after", after);
        }
        if (check.Where?.Before is { } before)
        {
            yield return ("where.before", before);
        }
    }

    public static string? DuringEvent(CheckInput check)
    {
        ArgumentNullException.ThrowIfNull(check);
        return check.Where?.During?.Event;
    }

    public static bool HoldsJudge(JsonElement expected) =>
        expected.ValueKind switch
        {
            JsonValueKind.Object => expected.TryGetProperty(JudgeKey, out _)
                || expected.EnumerateObject().Any(property => HoldsJudge(property.Value)),
            JsonValueKind.Array => expected.EnumerateArray().Any(HoldsJudge),
            JsonValueKind.Undefined
            or JsonValueKind.String
            or JsonValueKind.Number
            or JsonValueKind.True
            or JsonValueKind.False
            or JsonValueKind.Null => false,
            _ => false,
        };

    public static IReadOnlyList<CheckProblem> MatcherProblems(JsonElement? expected, string path)
    {
        var problems = new List<CheckProblem>();
        AddMatcherProblems(problems, expected, path);
        return problems;
    }

    private static void AddMatcherProblems(List<CheckProblem> problems, JsonElement? expected, string path)
    {
        if (expected is not { } json)
        {
            return;
        }
        AddPatternProblems(problems, json, path);
        AddJudgeProblems(problems, json, path);
    }

    private static void AddPatternProblems(List<CheckProblem> problems, JsonElement node, string path)
    {
        switch (node.ValueKind)
        {
            case JsonValueKind.Object when node.EnumerateObject().ToList() is [{ Name: PatternKey } only]:
                if (only.Value.ValueKind == JsonValueKind.String && CompileError(only.Value.GetString() ?? "") is { } error)
                {
                    problems.Add(new CheckProblem($"{path}.{PatternKey}", $"The pattern is not a valid regular expression: {error}"));
                }
                break;
            case JsonValueKind.Object:
                foreach (var property in node.EnumerateObject())
                {
                    AddPatternProblems(problems, property.Value, $"{path}.{property.Name}");
                }
                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var element in node.EnumerateArray())
                {
                    AddPatternProblems(problems, element, $"{path}[{index++}]");
                }
                break;
            case JsonValueKind.Undefined:
            case JsonValueKind.String:
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
            default:
                break;
        }
    }

    private static void AddJudgeProblems(List<CheckProblem> problems, JsonElement node, string path)
    {
        switch (node.ValueKind)
        {
            case JsonValueKind.Object when node.TryGetProperty(JudgeKey, out var spec):
                if (node.EnumerateObject().Count() > 1)
                {
                    problems.Add(new CheckProblem(path, $"'{JudgeKey}' must be the only property of its object; this one has others."));
                }
                else
                {
                    AddJudgeSpecProblems(problems, spec, $"{path}.{JudgeKey}");
                }
                break;
            case JsonValueKind.Object:
                foreach (var property in node.EnumerateObject())
                {
                    AddJudgeProblems(problems, property.Value, $"{path}.{property.Name}");
                }
                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var element in node.EnumerateArray())
                {
                    AddJudgeProblems(problems, element, $"{path}[{index++}]");
                }
                break;
            case JsonValueKind.Undefined:
            case JsonValueKind.String:
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
            default:
                break;
        }
    }

    private static void AddJudgeSpecProblems(List<CheckProblem> problems, JsonElement spec, string path)
    {
        if (spec.ValueKind != JsonValueKind.Object)
        {
            problems.Add(new CheckProblem(path, $"'{JudgeKey}' is an object with '{Description}' and/or '{Examples}'."));
            return;
        }
        foreach (var property in spec.EnumerateObject().Where(property => property.Name is not (Description or Examples)))
        {
            problems.Add(new CheckProblem(path, $"'{JudgeKey}' has no key '{property.Name}' (allowed: {Description}, {Examples})."));
        }
        var hasDescription = spec.TryGetProperty(Description, out var description);
        var hasExamples = spec.TryGetProperty(Examples, out var examples);
        if (!hasDescription && !hasExamples)
        {
            problems.Add(new CheckProblem(path, $"'{JudgeKey}' needs '{Description}' and/or '{Examples}'."));
        }
        if (hasDescription && (description.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(description.GetString())))
        {
            problems.Add(new CheckProblem($"{path}.{Description}", "The description is a non-empty string."));
        }
        if (hasExamples && (examples.ValueKind != JsonValueKind.Array || examples.GetArrayLength() == 0))
        {
            problems.Add(new CheckProblem($"{path}.{Examples}", "The examples are a non-empty list of values."));
        }
    }

    private static void AddDuringProblems(List<CheckProblem> problems, CheckInput check, string path)
    {
        if (check.Where?.During is not { } during)
        {
            return;
        }
        if (string.IsNullOrWhiteSpace(during.Event))
        {
            problems.Add(new CheckProblem($"{path}.where.during.event", "during names the event type that opens the state."));
        }
        AddMatcherProblems(problems, during.Data, $"{path}.where.during.data");
        if (during.Data is { } data && HoldsJudge(data))
        {
            problems.Add(
                new CheckProblem(
                    $"{path}.where.during.data",
                    $"'{JudgeKey}' cannot open a state: a model would be asked about every event; use a $pattern or a literal value."
                )
            );
        }
        var judged = check switch
        {
            JudgeCheck => true,
            ToolCalledCheck called => IsJudgedBy(called.Args) || IsJudgedBy(called.Result),
            EventCheck emitted => IsJudgedBy(emitted.Data),
            _ => false,
        };
        if (judged)
        {
            problems.Add(
                new CheckProblem(
                    $"{path}.where.during",
                    "A check a model judges cannot be limited to a span: leave out 'during', or judge with a text, a $pattern or a literal value."
                )
            );
        }
    }

    private static bool IsJudgedBy(JsonElement? expected) => expected is { } json && HoldsJudge(json);

    private static void AddMetricProblems(List<CheckProblem> problems, MetricCheck metric, string path)
    {
        if (string.IsNullOrWhiteSpace(metric.Metric))
        {
            problems.Add(new CheckProblem($"{path}.metric", "A metric check names a metric of agent.yaml."));
        }
        if (metric.Min is null && metric.Max is null)
        {
            problems.Add(new CheckProblem(path, "A metric check needs at least one of 'min', 'max'."));
        }
        if (metric.Min is { } min && !double.IsFinite(min))
        {
            problems.Add(new CheckProblem($"{path}.min", "min is a number."));
        }
        if (metric.Max is { } max && !double.IsFinite(max))
        {
            problems.Add(new CheckProblem($"{path}.max", "max is a number."));
        }
        if (metric.Min > metric.Max)
        {
            problems.Add(new CheckProblem($"{path}.min", "min is above max, so no value can pass."));
        }
    }

    private static void AddCitedProblems(List<CheckProblem> problems, CitedCheck cited, string path)
    {
        if (cited.Sources.Count == 0)
        {
            problems.Add(new CheckProblem($"{path}.sources", "A cited check needs at least one source."));
        }
        for (var i = 0; i < cited.Sources.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(cited.Sources[i]))
            {
                problems.Add(new CheckProblem($"{path}.sources[{i}]", "A source is not empty."));
            }
        }
    }

    private static void AddTextProblems(List<CheckProblem> problems, TextCheck text, string path)
    {
        if (text.Contains is null && text.NotContains is null && text.Pattern is null)
        {
            problems.Add(new CheckProblem(path, "A text check needs at least one of 'contains', 'notContains', 'pattern'."));
        }
        if (text.Contains is { Count: 0 })
        {
            problems.Add(new CheckProblem($"{path}.contains", "contains is a text or a list of at least one text; leave it out instead."));
        }
        if (text.NotContains is { Count: 0 })
        {
            problems.Add(
                new CheckProblem($"{path}.notContains", "notContains is a text or a list of at least one text; leave it out instead.")
            );
        }
        if (text.Pattern is not null && CompileError(text.Pattern) is { } error)
        {
            problems.Add(new CheckProblem($"{path}.pattern", $"The pattern is not a valid regular expression: {error}"));
        }
    }

    private static void AddEventProblems(List<CheckProblem> problems, EventCheck emitted, string path)
    {
        var bounded = emitted.Min is not null || emitted.Max is not null || emitted.Exactly is not null;
        if (emitted.Last is true && bounded)
        {
            problems.Add(new CheckProblem($"{path}.last", "'last' compares one event: leave out 'min', 'max' and 'exactly'."));
        }
        if (emitted.Last is true && emitted.Data is null)
        {
            problems.Add(new CheckProblem($"{path}.last", "'last' compares the last event with 'data': give the data it must contain."));
        }
        if (bounded && emitted.Data is { } data && HoldsJudge(data))
        {
            problems.Add(
                new CheckProblem(
                    $"{path}.data",
                    $"'{JudgeKey}' cannot be counted: leave out the bounds, or use a $pattern or a literal value."
                )
            );
        }
        if (emitted.Exactly is not null && (emitted.Min is not null || emitted.Max is not null))
        {
            problems.Add(new CheckProblem($"{path}.exactly", "'exactly' stands alone: leave out 'min' and 'max'."));
        }
        if (emitted.Exactly is < 1 or > MostEventsCounted)
        {
            problems.Add(
                new CheckProblem(
                    $"{path}.exactly",
                    $"exactly is from 1 to {MostEventsCounted}; for none, write an event-not-emitted check."
                )
            );
        }
        if (emitted.Min is < 0 or > MostEventsCounted)
        {
            problems.Add(new CheckProblem($"{path}.min", $"min is from 0 to {MostEventsCounted}."));
        }
        if (emitted.Min is 0 && emitted.Max is null)
        {
            problems.Add(new CheckProblem($"{path}.min", "min 0 alone always holds: give 'max' too, or leave the check out."));
        }
        if (emitted.Max is < 1 or > MostEventsCounted)
        {
            problems.Add(
                new CheckProblem($"{path}.max", $"max is from 1 to {MostEventsCounted}; for none, write an event-not-emitted check.")
            );
        }
        if (emitted.Min > emitted.Max)
        {
            problems.Add(new CheckProblem($"{path}.min", "min is above max, so no count can pass."));
        }
    }

    private static void AddMessageCountProblems(List<CheckProblem> problems, MessageCountCheck count, string path)
    {
        if (count.Min is null && count.Max is null && count.Exactly is null)
        {
            problems.Add(new CheckProblem(path, "A message-count check needs at least one of 'min', 'max', 'exactly'."));
        }
        if (count.Exactly is not null && (count.Min is not null || count.Max is not null))
        {
            problems.Add(new CheckProblem($"{path}.exactly", "'exactly' stands alone: leave out 'min' and 'max'."));
        }
        if (count.Min is < 1 or > MostMessagesCounted)
        {
            problems.Add(
                new CheckProblem($"{path}.min", $"min is from 1 to {MostMessagesCounted}; at least 0 always holds, so leave it out.")
            );
        }
        if (count.Max is < 0 or > MostMessagesCounted)
        {
            problems.Add(new CheckProblem($"{path}.max", $"max is from 0 to {MostMessagesCounted}."));
        }
        if (count.Exactly is < 0 or > MostMessagesCounted)
        {
            problems.Add(new CheckProblem($"{path}.exactly", $"exactly is from 0 to {MostMessagesCounted}."));
        }
        if (count.Min > count.Max)
        {
            problems.Add(new CheckProblem($"{path}.min", "min is above max, so no count can pass."));
        }
    }

    private static string? CompileError(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.None, PatternTimeout);
            return null;
        }
        catch (ArgumentException error)
        {
            return error.Message;
        }
    }
}
