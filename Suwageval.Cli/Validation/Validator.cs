using System.Text.Json;
using Suwageval.AgentSdk.Agents;
using Suwageval.AgentSdk.Conversations;
using Suwageval.Cli.Files;
using Suwageval.Contracts;
using Suwageval.Contracts.Agents;
using Suwageval.Contracts.Checks;
using Suwageval.Contracts.Monitoring;
using Suwageval.Contracts.Samples;
using Suwageval.Contracts.Scenarios;

namespace Suwageval.Cli.Validation;

internal static class Validator
{
    public static ValidationResult Validate(AgentFolder folder, AgentContract? contract = null)
    {
        ArgumentNullException.ThrowIfNull(folder);
        var result = Validate(folder.AgentFile, folder.AgentText, folder.Scenarios, contract);
        if (folder.MonitoringChecks is not { } file)
        {
            return result;
        }
        var problems = new List<Problem>();
        var read = MonitoringChecksFileReader.Read(file.File, file.Text, problems);
        if (read is { } monitoring)
        {
            var (source, checks) = monitoring;
            problems.AddRange(MonitoringCheckRules.Problems(checks).Select(problem => source.Problem(problem.Path, problem.Message)));
            for (var i = 0; i < checks.Count; i++)
            {
                CheckNames(source, checks[i], $"checks[{i}]", contract, problems);
            }
        }
        return result with { Problems = [.. result.Problems, .. problems], MonitoringChecks = read?.Checks ?? [] };
    }

    public static ValidationResult Validate(
        string agentFile,
        string? agent,
        IReadOnlyList<SourceText> scenarioFiles,
        AgentContract? contract = null
    )
    {
        var problems = new List<Problem>();
        LoadedAgent? loadedAgent = null;
        if (agent is null)
        {
            problems.Add(new Problem(agentFile, "", "The agent file does not exist.", null, null));
        }
        else
        {
            loadedAgent = AgentFileReader.Read(agentFile, agent, problems);
        }

        var scenarioKeys = new Dictionary<string, string>();
        var checkKeys = new Dictionary<string, string>();
        var guardrailIds = new Dictionary<string, string>();
        var checkCount = 0;
        var loadedScenarios = new List<LoadedScenario>();
        foreach (var file in scenarioFiles)
        {
            var loaded = ScenarioFileReader.Read(file.File, file.Text, problems);
            if (loaded is null)
            {
                continue;
            }
            loadedScenarios.Add(loaded);
            checkCount += loaded.Checks.Count;
            CheckScenario(loaded, contract, scenarioKeys, checkKeys, guardrailIds, problems);
        }
        if (loadedAgent is not null)
        {
            CheckMetrics(loadedAgent, loadedScenarios, contract, problems);
        }
        return new ValidationResult(problems, loadedScenarios.Count, checkCount) { Agent = loadedAgent, LoadedScenarios = loadedScenarios };
    }

    private static void CheckMetrics(LoadedAgent agent, List<LoadedScenario> scenarios, AgentContract? contract, List<Problem> problems)
    {
        if (contract is not null)
        {
            problems.AddRange(
                MetricRules
                    .ContractProblems(agent.Definition.Metrics, contract)
                    .Select(problem => agent.Source.Problem(problem.Path, problem.Message))
            );
        }
        var definitions = agent.Definition.Metrics ?? [];
        var names = definitions.Select(metric => metric.Name).ToList();
        foreach (var loaded in scenarios)
        {
            for (var i = 0; i < loaded.Checks.Count; i++)
            {
                if (
                    loaded.Checks[i] is MetricCheck { Where.During: { } during } spanned
                    && definitions.FirstOrDefault(definition => definition.Name == spanned.Metric) is { } measured
                    && measured.Event == during.Event
                )
                {
                    problems.Add(
                        loaded.Source.Problem(
                            $"checks[{i}].where.during.event",
                            $"The metric '{spanned.Metric}' is measured on event {measured.Event}, which is also the during event: events of the during type never fall inside a span, so nothing could be measured. Use another event in during."
                        )
                    );
                }
                if (loaded.Checks[i] is MetricCheck metric && !names.Contains(metric.Metric))
                {
                    var known = names.Count == 0 ? "none" : string.Join(", ", names);
                    problems.Add(
                        loaded.Source.Problem(
                            $"checks[{i}].metric",
                            $"The agent defines no metric '{metric.Metric}' in agent.yaml (its metrics: {known}): define it under 'metrics:' or fix the name."
                        )
                    );
                }
            }
        }
    }

    private static void CheckScenario(
        LoadedScenario loaded,
        AgentContract? contract,
        Dictionary<string, string> scenarioKeys,
        Dictionary<string, string> checkKeys,
        Dictionary<string, string> guardrailIds,
        List<Problem> problems
    )
    {
        var source = loaded.Source;
        var scenario = loaded.Scenario;

        CheckKey(source, "key", scenario.Key, scenarioKeys, "scenario", problems);
        for (var i = 0; i < scenario.Tags.Count; i++)
        {
            if (!Kebab.IsValid(scenario.Tags[i]))
            {
                problems.Add(
                    source.Problem($"tags[{i}]", $"The tag '{scenario.Tags[i]}' is not lowercase kebab-case (like 'refund-flow').")
                );
            }
        }
        if (SampleRules.Problem(scenario.Samples, "samples") is { } samplesProblem)
        {
            problems.Add(source.Problem("samples", samplesProblem));
        }
        CheckGuardrail(loaded, guardrailIds, problems);
        foreach (var (path, message) in ContinuationRules.Problems(scenario))
        {
            problems.Add(source.Problem(path, message));
        }
        if (scenario.Conversation.Count == 0)
        {
            problems.Add(source.Problem("conversation", "The conversation has no items; the agent needs a message to answer."));
        }

        if (scenario.Fixtures is not null && contract is { Context.FixturesSchema: null })
        {
            problems.Add(
                source.Problem("fixtures", "The scenario has fixtures, but the agent's contract declares no context.fixturesSchema.")
            );
        }
        if (
            contract is { Context.FixturesSchema: { } fixturesSchema }
            && MissingFixtures(fixturesSchema, scenario.Fixtures) is { Count: > 0 } missing
        )
        {
            problems.Add(
                source.Problem(
                    "fixtures",
                    scenario.Fixtures is null
                        ? $"The agent requires fixtures ({string.Join(", ", missing)}); this scenario has none."
                        : $"The agent requires fixtures this scenario does not give: {string.Join(", ", missing)}."
                )
            );
        }

        CheckConversation(loaded, contract, problems);

        for (var i = 0; i < loaded.Checks.Count; i++)
        {
            CheckCheck(source, loaded.Checks[i], $"checks[{i}]", contract, checkKeys, problems);
            if (ContinuationRules.CheckProblem(loaded.Checks[i], scenario.Continuation) is { } turnProblem)
            {
                problems.Add(source.Problem($"checks[{i}].where.turn", turnProblem));
            }
        }
    }

    private static void CheckGuardrail(LoadedScenario loaded, Dictionary<string, string> guardrailIds, List<Problem> problems)
    {
        if (loaded.Scenario.AcGuardrail is not { } guardrail)
        {
            return;
        }
        var source = loaded.Source;
        problems.AddRange(AcGuardrailRules.Problems(guardrail).Select(problem => source.Problem(problem.Path, problem.Message)));
        if (guardrailIds.TryGetValue(guardrail.Id, out var other))
        {
            problems.Add(source.Problem("acGuardrail.id", AcGuardrailRules.Duplicate(guardrail.Id, other)));
        }
        else
        {
            guardrailIds[guardrail.Id] = $"{loaded.Scenario.Key}' in '{source.File}";
        }
        if (loaded.Checks.Count == 0)
        {
            problems.Add(source.Problem("acGuardrail", AcGuardrailRules.NoChecks));
        }
    }

    private static void CheckConversation(LoadedScenario loaded, AgentContract? contract, List<Problem> problems)
    {
        var source = loaded.Source;
        var callIds = new HashSet<string>();
        for (var i = 0; i < loaded.Scenario.Conversation.Count; i++)
        {
            var path = $"conversation[{i}]";
            switch (loaded.Scenario.Conversation[i])
            {
                case ToolCall call:
                    callIds.Add(call.Id);
                    CheckTool(source, call.Agent is null ? $"{path}.name" : $"{path}.agent", call.Name, call.Agent, contract, problems);
                    break;
                case ToolResult result when !callIds.Contains(result.CallId):
                    problems.Add(source.Problem($"{path}.callId", $"No earlier tool_call has the id '{result.CallId}'."));
                    break;
                case Retrieval when contract is { Context.UsesRetrieval: false }:
                    problems.Add(source.Problem(path, "A retrieval item needs 'usesRetrieval: true' in the agent's contract."));
                    break;
                case Event conversationEvent when contract is not null && !EventTypes(contract).Contains(conversationEvent.Type):
                    problems.Add(source.Problem($"{path}.type", UnknownEvent(conversationEvent.Type, contract)));
                    break;
                default:
                    break;
            }
        }
    }

    private static void CheckCheck(
        YamlSource source,
        CheckInput check,
        string path,
        AgentContract? contract,
        Dictionary<string, string> checkKeys,
        List<Problem> problems
    )
    {
        problems.AddRange(CheckRules.Problems(check, path).Select(problem => source.Problem(problem.Path, problem.Message)));
        CheckUnique(source, $"{path}.key", check.Key, checkKeys, "check", problems);
        CheckNames(source, check, path, contract, problems);
    }

    private static void CheckNames(YamlSource source, CheckInput check, string path, AgentContract? contract, List<Problem> problems)
    {
        if (contract is not null)
        {
            if (CheckRules.NamedTool(check) is { } named)
            {
                CheckTool(source, named.By is null ? $"{path}.tool" : $"{path}.by", named.Tool, named.By, contract, problems);
            }
            if (CheckRules.NamedEvent(check) is { } eventType)
            {
                CheckEvent(source, $"{path}.event", eventType, contract, problems);
            }
            if (CheckRules.DuringEvent(check) is { } duringEvent)
            {
                CheckEvent(source, $"{path}.where.during.event", duringEvent, contract, problems);
            }
            foreach (var (anchorPath, name) in CheckRules.Anchors(check))
            {
                CheckAnchor(source, $"{path}.{anchorPath}", name, contract, problems);
            }
        }
    }

    private static void CheckKey(
        YamlSource source,
        string path,
        string key,
        Dictionary<string, string> seen,
        string what,
        List<Problem> problems
    )
    {
        if (!Kebab.IsValid(key))
        {
            problems.Add(source.Problem(path, $"The {what} key '{key}' is not lowercase kebab-case (like 'refund-happy-path')."));
        }
        CheckUnique(source, path, key, seen, what, problems);
    }

    private static void CheckUnique(
        YamlSource source,
        string path,
        string key,
        Dictionary<string, string> seen,
        string what,
        List<Problem> problems
    )
    {
        if (!seen.TryAdd(key, source.File))
        {
            problems.Add(source.Problem(path, $"The {what} key '{key}' is already used in {seen[key]}."));
        }
    }

    private static void CheckTool(
        YamlSource source,
        string path,
        string tool,
        string? agent,
        AgentContract? contract,
        List<Problem> problems
    )
    {
        if (contract is null)
        {
            return;
        }
        if (agent is null)
        {
            if (!AllTools(contract).Contains(tool))
            {
                var known = string.Join(", ", AllTools(contract));
                problems.Add(
                    source.Problem(
                        path,
                        $"Neither an agent nor the system's code (context.tools) has the tool '{tool}' (the tools: {known})."
                    )
                );
            }
            return;
        }
        if (contract.Context.Tools.Any(t => t.Name == tool))
        {
            var field = path[(path.LastIndexOf('.') + 1)..];
            problems.Add(
                source.Problem(
                    path,
                    $"The tool '{tool}' is called by the system's code (context.tools), not by an agent: remove '{field}: {agent}'."
                )
            );
            return;
        }
        var owner = contract.Agents.FirstOrDefault(declared => declared.Name == agent);
        if (owner is null)
        {
            var known = string.Join(", ", contract.Agents.Select(declared => declared.Name));
            problems.Add(source.Problem(path, $"The system has no agent '{agent}' (its agents: {known})."));
        }
        else if (owner.Tools.All(t => t.Name != tool))
        {
            var known = string.Join(", ", owner.Tools.Select(t => t.Name));
            problems.Add(source.Problem(path, $"The agent '{agent}' has no tool '{tool}' (its tools: {known})."));
        }
    }

    private static IEnumerable<string> AllTools(AgentContract contract) =>
        contract.Agents.SelectMany(agent => agent.Tools).Concat(contract.Context.Tools).Select(tool => tool.Name).Distinct();

    private static void CheckAnchor(YamlSource source, string path, string? name, AgentContract contract, List<Problem> problems)
    {
        if (name is not null && !AllTools(contract).Contains(name) && !EventTypes(contract).Contains(name))
        {
            problems.Add(source.Problem(path, $"'{name}' is neither a tool of the agent nor one of its event types."));
        }
    }

    private static void CheckEvent(YamlSource source, string path, string type, AgentContract? contract, List<Problem> problems)
    {
        if (contract is not null && !EventTypes(contract).Contains(type))
        {
            problems.Add(source.Problem(path, UnknownEvent(type, contract)));
        }
    }

    private static HashSet<string> EventTypes(AgentContract? contract) =>
        [.. contract?.Context.Events.Select(declared => declared.Type) ?? []];

    private static string UnknownEvent(string type, AgentContract? contract)
    {
        var known = string.Join(", ", EventTypes(contract));
        return $"The agent does not declare the event type '{type}' in its contract (declared: {(known.Length == 0 ? "none" : known)}).";
    }

    private static List<string> MissingFixtures(JsonElement schema, JsonElement? fixtures)
    {
        if (
            schema.ValueKind != JsonValueKind.Object
            || !schema.TryGetProperty("required", out var required)
            || required.ValueKind != JsonValueKind.Array
        )
        {
            return [];
        }
        return
        [
            .. required
                .EnumerateArray()
                .Select(key => key.ValueKind == JsonValueKind.String ? key.GetString() : null)
                .OfType<string>()
                .Where(key => fixtures is not { ValueKind: JsonValueKind.Object } given || !given.TryGetProperty(key, out _)),
        ];
    }
}
