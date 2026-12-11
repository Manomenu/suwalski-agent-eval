using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Suwageval.AgentSdk;
using Suwageval.AgentSdk.Agents;
using Suwageval.Contracts.Agents;
using Suwageval.Contracts.Checks;
using Suwageval.Contracts.Runs;
using Suwageval.Server.Evaluation.Runs;
using Suwageval.Server.Tests.Api;
using static Suwageval.Server.Tests.Evaluation.Checks.Items;

namespace Suwageval.Server.Tests.Evaluation.Runs;

public sealed class AgentMetricsTests(TestDatabase database, ClassServer server) : IClassFixture<ClassServer>
{
    private const string Turn = """
        {"items":[
          {"kind":"Event","type":"step.entered","data":{"step":"greet"}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":1000}},
          {"kind":"Event","type":"step.entered","data":{"step":"warn-surge"}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":5000}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":2000}},
          {"kind":"Event","type":"step.entered","data":{"step":"close"}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":3000}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":4000}},
          {"kind":"AssistantMessage","text":"Done."}
        ]}
        """;

    private const string TenTurn = """
        {"items":[
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":7000}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":1000}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":10000}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":4000}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":2000}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":9000}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":5000}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":3000}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":8000}},
          {"kind":"Event","type":"reply.sent","data":{"latencyMs":6000}},
          {"kind":"AssistantMessage","text":"Done."}
        ]}
        """;

    private readonly WebApplicationFactory<Program> app = server.App;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static AgentContract Contract { get; } =
        SeededAgent.ExampleVersion with
        {
            Context = SeededAgent.ExampleVersion.Context with
            {
                Events =
                [
                    new EventDeclaration
                    {
                        Type = "reply.sent",
                        DataSchema = Json("""{"type":"object","properties":{"latencyMs":{"type":"integer"}}}"""),
                    },
                    new EventDeclaration
                    {
                        Type = "step.entered",
                        DataSchema = Json("""{"type":"object","properties":{"step":{"type":"string"}}}"""),
                    },
                ],
            },
        };

    private static MetricDefinition AnswerTime(string name = "answer-time", string value = "latencyMs") =>
        new()
        {
            Name = name,
            Description = "How long the agent took to send a reply.",
            Event = "reply.sent",
            Value = value,
            Unit = MetricUnit.Ms,
            Better = MetricBetter.Lower,
        };

    private static MetricDefinition NeverEmitted() =>
        new()
        {
            Name = "surge-warnings",
            Description = "How many surge warnings were sent.",
            Event = "reply.sent",
            Data = Json("""{"latencyMs":-1}"""),
            Value = "latencyMs",
            Unit = MetricUnit.Count,
            Better = MetricBetter.Lower,
        };

    private static MetricCheck Bound(string key, MetricStat stat, double max, CheckDuring? during = null, string metric = "answer-time") =>
        new()
        {
            Key = key,
            ScenarioKey = "surge",
            Metric = metric,
            Stat = stat,
            Max = max,
            Where = during is null ? null : new CheckWhere { During = during },
        };

    private HttpClient Client()
    {
        _ = database.DataSource;
        return app.CreateClient();
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string url) =>
        await client.GetFromJsonAsync<T>(new Uri(url, UriKind.Relative), ContractJson.Options, Cancellation)
        ?? throw new InvalidOperationException("no body");

    private async Task<(SeededAgent Agent, FakeAgent Fake)> SeedAsync(
        IReadOnlyList<MetricDefinition> metrics,
        IReadOnlyList<CheckInput> checks,
        string turn = Turn
    )
    {
        var fake = await FakeAgent.AlwaysAsync(turn);
        fake.ServeContract(Contract);
        var agent = await SeededAgent.CreateAsync(
            database.DataSource,
            fake.Url.AbsoluteUri,
            [SeededAgent.Scenario("surge")],
            checks,
            Contract
        );
        await PushAsync(agent, metrics);
        return (agent, fake);
    }

    private async Task PushAsync(SeededAgent agent, IReadOnlyList<MetricDefinition>? metrics)
    {
        var response = await Client()
            .PostAsJsonAsync(
                new Uri("/agents", UriKind.Relative),
                new AgentDefinition
                {
                    Name = agent.Name,
                    EndpointUrl = agent.EndpointUrl,
                    Metrics = metrics,
                },
                ContractJson.Options,
                Cancellation
            );
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(Cancellation));
    }

    private async Task<Guid> RunAsync(SeededAgent agent)
    {
        var response = await Client()
            .PostAsJsonAsync(new Uri("/eval/runs", UriKind.Relative), new RunRequest { Agent = agent.Name }, Cancellation);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<RunCreated>(Cancellation) ?? throw new InvalidOperationException("no body");
        var run = await app.Services.GetRequiredService<RunStore>().ClaimNextAsync(agent.Id, Cancellation);
        await app
            .Services.GetRequiredService<RunExecutor>()
            .ExecuteAsync(run ?? throw new InvalidOperationException("not queued"), Cancellation);
        return created.RunId;
    }

    private static CheckSampleResult Verdict(RunResults results, string key) =>
        Assert.Single(Assert.Single(results.Scenarios).Checks, check => check.Key == key).Samples.Single();

    [Fact]
    [Trait("criterion", "AC-agent-metrics-1")]
    public async Task A_push_refuses_a_metric_with_a_bad_name_unit_or_missing_description_with_its_path()
    {
        var response = await Client()
            .PostAsJsonAsync(
                new Uri("/agents", UriKind.Relative),
                new AgentDefinition
                {
                    Name = AgentStoreTestsName(),
                    EndpointUrl = "http://agent.test",
                    Metrics = [AnswerTime("Bad Name") with { Description = " " }, AnswerTime("twin"), AnswerTime("twin")],
                },
                ContractJson.Options,
                Cancellation
            );

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(["metrics[0].name", "metrics[0].description", "metrics[2].name"], await TestServer.MistakesAt(response));
    }

    private static string AgentStoreTestsName() => $"metrics-{Guid.NewGuid():N}";

    [Fact]
    [Trait("criterion", "AC-agent-metrics-2")]
    public async Task A_run_shows_each_metric_with_its_values_at_their_items_and_its_median_and_p90_and_the_turn_time_the_same_way()
    {
        var (agent, fake) = await SeedAsync([AnswerTime(), NeverEmitted()], []);
        await using var _ = fake;

        var id = await RunAsync(agent);
        var results = await GetAsync<RunResults>(Client(), $"/eval/runs/{id}/results");

        var answer = results.Metrics.Single(metric => metric.Name == "answer-time");
        Assert.Equal((MetricSource.Agent, MetricUnit.Ms, 5), (answer.Source, answer.Unit, answer.Count));
        Assert.Equal([1000, 5000, 2000, 3000, 4000], answer.Values);
        Assert.Equal((3000, 5000), (answer.Median, answer.P90));
        Assert.False(string.IsNullOrWhiteSpace(answer.Description));
        var sample = results.Scenarios.Single().Samples.Single();
        Assert.Equal([1, 3, 4, 6, 7], sample.Metrics.Where(value => value.Metric == "answer-time").Select(value => value.Index));
        var none = results.Metrics.Single(metric => metric.Name == "surge-warnings");
        Assert.Equal((0, null, null), (none.Count, none.Median, none.P90));
        var turnTime = results.Metrics.Single(metric => metric.Source == MetricSource.Suwageval);
        Assert.Equal(["answer-time", "surge-warnings", "turn-time"], results.Metrics.Select(metric => metric.Name));
        Assert.Equal((MetricUnit.Ms, results.MedianMs), (turnTime.Unit, turnTime.Median));
    }

    [Fact]
    [Trait("criterion", "AC-agent-metrics-2")]
    public async Task With_ten_values_the_median_averages_the_two_middle_ones_and_p90_is_the_ninth_not_the_max()
    {
        var (agent, fake) = await SeedAsync(
            [AnswerTime()],
            [Bound("p90-ok", MetricStat.P90, 9000), Bound("max-too-slow", MetricStat.Max, 9000)],
            TenTurn
        );
        await using var _ = fake;

        var id = await RunAsync(agent);
        var results = await GetAsync<RunResults>(Client(), $"/eval/runs/{id}/results");
        var trend = await GetAsync<IReadOnlyList<RunPassRates>>(Client(), $"/eval/agents/{agent.Name}/pass-rates");

        var answer = results.Metrics.Single(metric => metric.Name == "answer-time");
        Assert.Equal((10, 5500, 9000), (answer.Count, answer.Median, answer.P90));
        Assert.True(Verdict(results, "p90-ok").Passed);
        Assert.False(Verdict(results, "max-too-slow").Passed);
        var point = trend.Single(candidate => candidate.RunId == id).Metrics.Single(metric => metric.Name == "answer-time");
        Assert.Equal((5500, 9000), (point.Median, point.P90));
    }

    [Fact]
    [Trait("criterion", "AC-agent-metrics-3")]
    public async Task A_metric_changed_by_a_push_applies_to_a_finished_run()
    {
        var (agent, fake) = await SeedAsync([AnswerTime()], []);
        await using var _ = fake;
        var id = await RunAsync(agent);
        var before = await GetAsync<RunResults>(Client(), $"/eval/runs/{id}/results");

        await PushAsync(agent, [AnswerTime("reply-time")]);
        var after = await GetAsync<RunResults>(Client(), $"/eval/runs/{id}/results");

        Assert.Equal(["answer-time", "turn-time"], before.Metrics.Select(metric => metric.Name));
        Assert.Equal(["reply-time", "turn-time"], after.Metrics.Select(metric => metric.Name));
        Assert.Equal(5, after.Metrics[0].Count);
        var detail = await GetAsync<AgentDetail>(Client(), $"/agents/{agent.Name}");
        Assert.Equal(["reply-time"], detail.Metrics?.Select(metric => metric.Name));
    }

    [Fact]
    [Trait("criterion", "AC-agent-metrics-4")]
    public async Task The_trend_and_the_comparison_carry_each_metrics_median_and_p90_per_run()
    {
        var (agent, fake) = await SeedAsync([AnswerTime()], [Bound("fast-enough", MetricStat.Max, 9000)]);
        await using var _ = fake;
        var first = await RunAsync(agent);
        var second = await RunAsync(agent);

        var trend = await GetAsync<IReadOnlyList<RunPassRates>>(Client(), $"/eval/agents/{agent.Name}/pass-rates");
        var comparison = await GetAsync<RunComparison>(Client(), $"/eval/runs/compare?runs={first}&runs={second}");

        Assert.NotEmpty(trend);
        foreach (var point in trend)
        {
            var answer = point.Metrics.Single(metric => metric.Name == "answer-time");
            Assert.Equal((5, 3000, 5000), (answer.Count, answer.Median, answer.P90));
            Assert.Contains(point.Metrics, metric => metric.Name == "turn-time");
            Assert.Equal(MetricBetter.Lower, answer.Better);
            Assert.Equal("How long the agent took to send a reply.", answer.Description);
            var bound = Assert.Single(answer.Bounds);
            Assert.Equal((MetricStat.Max, 9000), (bound.Stat, bound.Max));
        }
        Assert.Equal(2, comparison.Runs.Count);
        foreach (var run in comparison.Runs)
        {
            var answer = run.Metrics.Single(metric => metric.Name == "answer-time");
            Assert.Equal((MetricUnit.Ms, 3000, 5000), (answer.Unit, answer.Median, answer.P90));
        }
    }

    [Fact]
    [Trait("criterion", "AC-agent-metrics-4")]
    public async Task The_trend_lists_each_distinct_bound_of_a_metric_once()
    {
        var (agent, fake) = await SeedAsync(
            [AnswerTime()],
            [Bound("p90-fast", MetricStat.P90, 3000), Bound("p90-fast-too", MetricStat.P90, 3000), Bound("max-fast", MetricStat.Max, 9000)]
        );
        await using var _ = fake;
        await RunAsync(agent);

        var trend = await GetAsync<IReadOnlyList<RunPassRates>>(Client(), $"/eval/agents/{agent.Name}/pass-rates");

        var answer = Assert.Single(trend).Metrics.Single(metric => metric.Name == "answer-time");
        Assert.Equal([(MetricStat.P90, 3000), (MetricStat.Max, 9000)], answer.Bounds.Select(bound => (bound.Stat, bound.Max ?? 0)));
        Assert.Empty(Assert.Single(trend).Metrics.Single(metric => metric.Name == "turn-time").Bounds);
    }

    [Fact]
    [Trait("criterion", "AC-agent-metrics-4")]
    public async Task The_comparison_marks_a_metric_unchanged_against_the_baseline_and_gives_the_baseline_no_change()
    {
        var (agent, fake) = await SeedAsync([AnswerTime()], []);
        await using var _ = fake;
        var first = await RunAsync(agent);
        var second = await RunAsync(agent);

        var comparison = await GetAsync<RunComparison>(Client(), $"/eval/runs/compare?runs={first}&runs={second}&baseline={first}");

        var runs = Assert.IsAssignableFrom<BaselineComparison>(comparison.Baseline).Runs;
        Assert.Null(runs[0].Metrics.Single(metric => metric.Name == "answer-time").MedianChange);
        var change = runs[1].Metrics.Single(metric => metric.Name == "answer-time").MedianChange;
        Assert.Equal(new MetricChange(0, Contracts.Runs.Trend.Same), change);
    }

    [Fact]
    [Trait("criterion", "AC-agent-metrics-6")]
    public async Task A_metric_check_judges_the_samples_statistic_against_its_bound_and_passes_when_nothing_was_measured()
    {
        var (agent, fake) = await SeedAsync(
            [AnswerTime(), NeverEmitted()],
            [
                Bound("max-ok", MetricStat.Max, 5000),
                Bound("max-too-slow", MetricStat.Max, 4500),
                Bound("p90-too-slow", MetricStat.P90, 4000),
                Bound("median-ok", MetricStat.Median, 3000),
                Bound("nothing", MetricStat.Median, 1, metric: "surge-warnings"),
            ]
        );
        await using var _ = fake;

        var id = await RunAsync(agent);
        var results = await GetAsync<RunResults>(Client(), $"/eval/runs/{id}/results");

        Assert.True(Verdict(results, "max-ok").Passed);
        var slow = Verdict(results, "max-too-slow");
        Assert.False(slow.Passed);
        Assert.Equal((MetricStat.Max, null, 4500, 5000), (slow.Metric?.Stat, slow.Metric?.Min, slow.Metric?.Max, slow.Metric?.Statistic));
        Assert.Equal([1000, 5000, 2000, 3000, 4000], slow.Metric?.Values);
        Assert.Equal(MetricUnit.Ms, slow.Metric?.Unit);
        Assert.False(Verdict(results, "p90-too-slow").Passed);
        Assert.True(Verdict(results, "median-ok").Passed);
        var nothing = Verdict(results, "nothing");
        Assert.True(nothing.Passed);
        Assert.Contains("Nothing was measured", nothing.Message, StringComparison.Ordinal);
        Assert.Empty(nothing.Metric?.Values ?? [1]);
    }

    [Fact]
    [Trait("criterion", "AC-agent-metrics-7")]
    public async Task A_check_with_during_is_judged_in_each_span_on_its_own_and_fails_when_the_state_never_held()
    {
        var warn = new CheckDuring { Event = "step.entered", Data = Json("""{"step":"warn-surge"}""") };
        var (agent, fake) = await SeedAsync(
            [AnswerTime()],
            [
                Bound("warn-ok", MetricStat.Max, 5000, warn),
                Bound("warn-slow", MetricStat.Max, 4000, warn),
                Bound("every-step", MetricStat.Max, 4500, new CheckDuring { Event = "step.entered" }),
                Bound("never", MetricStat.Max, 99999, new CheckDuring { Event = "step.entered", Data = Json("""{"step":"missing"}""") }),
            ]
        );
        await using var _ = fake;

        var id = await RunAsync(agent);
        var results = await GetAsync<RunResults>(Client(), $"/eval/runs/{id}/results");

        Assert.True(Verdict(results, "warn-ok").Passed);
        var slow = Verdict(results, "warn-slow");
        Assert.False(slow.Passed);
        Assert.Equal([5000, 2000], slow.Metric?.Values);
        var everyStep = Verdict(results, "every-step");
        Assert.False(everyStep.Passed);
        Assert.Contains("span 2 of 3", everyStep.Message, StringComparison.Ordinal);
        var never = Verdict(results, "never");
        Assert.False(never.Passed);
        Assert.Contains("never held", never.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-agent-metrics-8")]
    public async Task Each_sample_carries_its_metric_values_with_the_item_they_were_measured_on()
    {
        var (agent, fake) = await SeedAsync([AnswerTime()], []);
        await using var _ = fake;

        var id = await RunAsync(agent);
        var sample = (await GetAsync<RunResults>(Client(), $"/eval/runs/{id}/results")).Scenarios.Single().Samples.Single();

        Assert.All(sample.Metrics, value => Assert.Equal("answer-time", value.Metric));
        Assert.All(sample.Metrics, value => Assert.IsType<Suwageval.AgentSdk.Conversations.Event>(sample.Output?[value.Index]));
        Assert.Equal([1000, 5000, 2000, 3000, 4000], sample.Metrics.Select(value => value.Value));
    }
}
