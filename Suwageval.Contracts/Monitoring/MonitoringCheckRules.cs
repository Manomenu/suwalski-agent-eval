using Suwageval.Contracts.Checks;

namespace Suwageval.Contracts.Monitoring;

public static class MonitoringCheckRules
{
    public static IReadOnlyList<CheckProblem> Problems(IReadOnlyList<CheckInput> checks)
    {
        ArgumentNullException.ThrowIfNull(checks);
        var problems = new List<CheckProblem>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < checks.Count; i++)
        {
            var check = checks[i];
            var path = $"checks[{i}]";
            problems.AddRange(CheckRules.Problems(check, path));
            if (check is MetricCheck)
            {
                problems.Add(
                    new CheckProblem(
                        $"{path}.type",
                        "A metric check judges a scenario's samples: a monitoring check is another type; use an event or text check."
                    )
                );
            }
            if (!keys.Add(check.Key))
            {
                problems.Add(new CheckProblem($"{path}.key", $"The key '{check.Key}' is there twice."));
            }
            if (check.ScenarioKey.Length > 0)
            {
                problems.Add(new CheckProblem($"{path}.scenarioKey", "A monitoring check belongs to the agent, not to a scenario."));
            }
            if (check.Samples is not null)
            {
                problems.Add(new CheckProblem($"{path}.samples", "A monitoring check runs once on each conversation: no samples."));
            }
            if (Math.Abs(check.PassThreshold - 1.0) > double.Epsilon)
            {
                problems.Add(
                    new CheckProblem($"{path}.passThreshold", "A monitoring check runs once on each conversation: no pass threshold.")
                );
            }
        }
        return problems;
    }
}
