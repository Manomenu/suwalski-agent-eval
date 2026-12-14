using System.Text.Json;
using Suwageval.AgentSdk;
using Suwageval.AgentSdk.Conversations;
using Suwageval.Contracts.Checks;
using Suwageval.Contracts.Runs;
using Suwageval.Server.Agents;
using Suwageval.Server.Evaluation.Checks;
using Suwageval.Server.Evaluation.Scenarios;
using Suwageval.Server.Problems;

namespace Suwageval.Server.Evaluation.Runs.Trend;

internal static class TrendEndpoints
{
    public static IEndpointRouteBuilder MapTrend(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.MapGet("/agents/{agent}/pass-rates", ListAsync)
            .Produces<IReadOnlyList<RunPassRates>>()
            .ProducesRefusal(StatusCodes.Status404NotFound);
        return app;
    }

    private static async Task<IResult> ListAsync(
        string agent,
        AgentStore agents,
        ScenarioStore scenarios,
        CheckStore checks,
        RunStore runs,
        TrendStore trend,
        CancellationToken cancellationToken
    )
    {
        var found = await agents.GetAsync(agent, cancellationToken);
        if (found is null)
        {
            return ProblemResults.AgentNotFound(agent);
        }
        var picked = EffectiveRuns.Pick(await runs.ListAsync(found.Id, cancellationToken), PassRateTrend.MaxRuns);
        var versions = (await agents.ListVersionsAsync(found.Id, cancellationToken)).ToDictionary(version => version.Id);
        var lifetimes = await scenarios.ListLifetimesAsync(found.Id, cancellationToken);
        var tagsOf = lifetimes.ToDictionary(scenario => scenario.Key, scenario => (IReadOnlyList<string>)scenario.Tags);
        var shownIds = picked.Select(point => point.Shown.Id).ToList();
        var checksOf = (await trend.ListTrendChecksAsync(shownIds, cancellationToken)).ToLookup(row => row.RunId);
        var durationsOf = (await trend.ListTrendDurationsAsync(shownIds, cancellationToken)).ToLookup(row => row.RunId);
        var outputsOf = (found.Metrics.Count == 0 ? [] : await trend.ListTrendOutputsAsync(shownIds, cancellationToken)).ToLookup(
            row => row.RunId,
            row => row.Output
        );
        var ranOf = (await trend.ListTrendScenariosAsync(shownIds, cancellationToken)).ToLookup(row => row.RunId);
        var boundsOf = (await checks.ListAsync(found.Id, cancellationToken: cancellationToken))
            .Select(StoredContent.Check)
            .OfType<MetricCheck>()
            .ToLookup(
                check => check.Metric,
                check => new MetricBound
                {
                    Stat = check.Stat,
                    Min = check.Min,
                    Max = check.Max,
                }
            );
        var points = new List<RunPassRates>();
        foreach (var (run, recheck) in picked)
        {
            var shown = recheck ?? run;
            if (
                PassRateTrend.Rates(
                    [
                        .. checksOf[shown.Id]
                            .Select(row => (row.ScenarioKey, RunReport.Reaches(row.SamplesPassed, row.Samples, row.PassThreshold))),
                    ],
                    [.. durationsOf[shown.Id].Select(row => (row.ScenarioKey, row.DurationMs))],
                    tagsOf,
                    TagCoverage.CompleteTags(run.CreatedAt, [.. ranOf[shown.Id].Select(row => row.ScenarioKey)], lifetimes)
                )
                is not { } rates
            )
            {
                continue;
            }
            var version = versions[run.AgentVersionId];
            points.Add(
                new RunPassRates
                {
                    RunId = run.Id,
                    CreatedAt = run.CreatedAt,
                    RecheckedBy = recheck?.Id,
                    AgentVersionId = version.Id,
                    LimitedToTags = run.Tags,
                    VersionLabel = version.Label,
                    DataVersion = run.DataVersion,
                    ModelNames = ContractContent.ModelNames(ContractContent.Read(version.Content)),
                    PassRate = rates.PassRate,
                    MedianMs = rates.MedianMs,
                    P95Ms = rates.P95Ms,
                    Metrics =
                    [
                        .. RunMetrics
                            .Points(
                                RunMetrics.Figures(
                                    found.Metrics,
                                    outputsOf[shown.Id]
                                        .SelectMany(output =>
                                            RunMetrics.SampleValues(
                                                found.Metrics,
                                                JsonSerializer.Deserialize<IReadOnlyList<ConversationItem>>(output, ContractJson.Options)
                                                    ?? []
                                            )
                                        ),
                                    [.. durationsOf[shown.Id].Select(row => row.DurationMs)]
                                )
                            )
                            .Select(point =>
                                point with
                                {
                                    Bounds =
                                    [
                                        .. boundsOf[point.Name]
                                            .Distinct()
                                            .OrderBy(bound => bound.Stat)
                                            .ThenBy(bound => bound.Min)
                                            .ThenBy(bound => bound.Max),
                                    ],
                                }
                            ),
                    ],
                    Tags = rates.Tags,
                }
            );
        }
        return Results.Ok(points);
    }
}
