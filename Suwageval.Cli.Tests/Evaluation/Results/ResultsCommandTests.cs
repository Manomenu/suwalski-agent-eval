using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Suwageval.AgentSdk;
using Suwageval.Contracts.Agents;
using Suwageval.Contracts.Checks;
using Suwageval.Contracts.Runs;

namespace Suwageval.Cli.Tests.Evaluation.Results;

public sealed class ResultsCommandTests
{
    private static readonly Guid RunId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private sealed class FakeApi(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri?.AbsolutePath ?? "");
            return Task.FromResult(answer(request));
        }
    }

    private static HttpResponseMessage Json<T>(T value) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(value, ContractJson.Options), Encoding.UTF8, "application/json"),
        };

    private static RunSummary Summary(RunStatus status) =>
        new()
        {
            Id = RunId,
            Agent = "example-agent",
            AgentVersionId = Guid.NewGuid(),
            EndpointUrl = "http://localhost:7010",
            Status = status,
            SamplesTotal = 1,
            SamplesDone = 1,
            ChecksPassed = 0,
            ChecksFailed = 1,
            CreatedAt = new FakeTimeProvider().GetUtcNow().UtcDateTime,
        };

    private static RunResults Failing(RunStatus status) =>
        new()
        {
            Run = Summary(status),
            Scenarios =
            [
                new ScenarioRunResult
                {
                    PassedFully = false,
                    Key = "refund",
                    Tags = [],
                    Revision = 1,
                    DefinitionYaml = "",
                    Samples = [],
                    Checks =
                    [
                        new CheckRunResult
                        {
                            Key = "refund-called",
                            Revision = 1,
                            LatestRevision = 1,
                            JudgedByModel = false,
                            Definition = new TextCheck
                            {
                                Key = "refund-called",
                                ScenarioKey = "refund",
                                Contains = ["x"],
                            },
                            Passed = false,
                            PassedFully = false,
                            PassRate = 0,
                            PassThreshold = 1,
                            Samples = [],
                        },
                    ],
                },
            ],
        };

    private static Func<HttpRequestMessage, HttpResponseMessage> Api()
    {
        var asks = 0;
        return request =>
            request.RequestUri?.AbsolutePath switch
            {
                var path when path == $"/eval/runs/{RunId}" => Json(Summary(asks++ == 0 ? RunStatus.Running : RunStatus.Done)),
                var path when path == $"/eval/runs/{RunId}/results" => Json(Failing(RunStatus.Done)),
                _ => new HttpResponseMessage(HttpStatusCode.NotFound),
            };
    }

    private static (int Exit, string Output, string Error, FakeApi Api, List<Uri> Opened) Results(
        Func<HttpRequestMessage, HttpResponseMessage> answer,
        params string[] args
    )
    {
        var api = new FakeApi(answer);
        using var http = new HttpClient(api, disposeHandler: false) { BaseAddress = new Uri("http://api.test/") };
        using var output = new StringWriter();
        using var error = new StringWriter();
        var opened = new List<Uri>();
        var exit = CliApp.Run(["results", .. args], new StringReader(""), output, error, http, opened.Add);
        return (exit, output.ToString(), error.ToString(), api, opened);
    }

    [Fact]
    public void Open_prints_and_opens_the_runs_page_on_the_web()
    {
        var (exit, output, error, _, opened) = Results(Api(), RunId.ToString(), "--open", "--server", "https://eval.example/");

        Assert.Equal(0, exit);
        Assert.Equal($"https://eval.example/runs/{RunId}{Environment.NewLine}", output);
        Assert.Empty(error);
        Assert.Equal([new Uri($"https://eval.example/runs/{RunId}")], opened);
    }

    [Fact]
    public void Open_with_print_opens_the_page_that_opens_the_print_dialog()
    {
        var (exit, output, error, _, opened) = Results(Api(), RunId.ToString(), "--open", "--print", "--server", "https://eval.example/");

        Assert.Equal(0, exit);
        Assert.Equal($"https://eval.example/runs/{RunId}?print=1{Environment.NewLine}", output);
        Assert.Empty(error);
        Assert.Equal([new Uri($"https://eval.example/runs/{RunId}?print=1")], opened);
    }

    [Fact]
    public void Print_without_open_is_refused_before_anything_is_asked()
    {
        var (exit, output, error, api, opened) = Results(Api(), RunId.ToString(), "--print");

        Assert.Equal(2, exit);
        Assert.Empty(output);
        Assert.Contains("--print needs --open", error, StringComparison.Ordinal);
        Assert.Empty(api.Paths);
        Assert.Empty(opened);
    }

    [Fact]
    public void A_run_that_does_not_exist_exits_2_and_opens_nothing()
    {
        var (exit, output, error, _, opened) = Results(_ => new HttpResponseMessage(HttpStatusCode.NotFound), RunId.ToString(), "--open");

        Assert.Equal(2, exit);
        Assert.Empty(output);
        Assert.Contains("404", error, StringComparison.Ordinal);
        Assert.Empty(opened);
    }

    [Fact]
    public void A_web_that_does_not_answer_exits_2()
    {
        var (exit, _, error, _, opened) = Results(_ => throw new HttpRequestException("connection refused"), RunId.ToString(), "--open");

        Assert.Equal(2, exit);
        Assert.Contains("could not be reached", error, StringComparison.Ordinal);
        Assert.Empty(opened);
    }

    [Fact]
    public void Json_waits_for_the_end_prints_the_results_opens_nothing_and_exits_by_the_checks()
    {
        var (exit, output, _, api, opened) = Results(Api(), RunId.ToString(), "--json");

        Assert.Equal(1, exit);
        Assert.Equal(2, api.Paths.Count(path => path == $"/eval/runs/{RunId}"));
        var printed = JsonSerializer.Deserialize<RunResults>(output, ContractJson.Options);
        Assert.Equal("refund-called", printed?.Scenarios[0].Checks[0].Key);
        Assert.Empty(opened);
    }

    [Fact]
    public void By_default_it_waits_for_the_end_and_prints_the_results_as_text_without_opening_anything()
    {
        var (exit, output, error, api, opened) = Results(Api(), RunId.ToString(), "--server", "https://eval.example/");

        Assert.Equal(1, exit);
        Assert.Empty(error);
        Assert.Empty(opened);
        Assert.Equal(2, api.Paths.Count(path => path == $"/eval/runs/{RunId}"));
        Assert.Contains($"run {RunId}  done", output, StringComparison.Ordinal);
        Assert.Contains("tags -  branch -", output, StringComparison.Ordinal);
        Assert.Contains("1 of 1 checks failed.", output, StringComparison.Ordinal);
        Assert.Contains("failing checks:", output, StringComparison.Ordinal);
        Assert.Contains("refund / refund-called  0% passed, needs 100%", output, StringComparison.Ordinal);
        Assert.Contains("turn time: median -, p95 -", output, StringComparison.Ordinal);
        Assert.EndsWith($"https://eval.example/runs/{RunId}", output.TrimEnd(), StringComparison.Ordinal);
    }

    private static RunResults WithMetrics() =>
        Failing(RunStatus.Done) with
        {
            Metrics =
            [
                new RunMetric
                {
                    Name = "answer-time",
                    Description = "How long a reply took.",
                    Unit = MetricUnit.Ms,
                    Better = MetricBetter.Lower,
                    Source = MetricSource.Agent,
                    Values = [1000, 2500, 9000],
                    Count = 3,
                    Median = 2500,
                    P90 = 9000,
                },
                new RunMetric
                {
                    Name = "retries",
                    Description = "Tool retries.",
                    Unit = MetricUnit.Count,
                    Better = MetricBetter.Lower,
                    Source = MetricSource.Agent,
                    Values = [],
                    Count = 0,
                },
                new RunMetric
                {
                    Name = "turn-time",
                    Description = "Turn time.",
                    Unit = MetricUnit.Ms,
                    Better = MetricBetter.Lower,
                    Source = MetricSource.Suwageval,
                    Values = [1000],
                    Count = 1,
                    Median = 1000,
                    P90 = 1000,
                },
            ],
        };

    [Fact]
    [Trait("criterion", "AC-agent-metrics-5")]
    public void Results_print_one_line_per_metric_with_its_count_median_and_p90()
    {
        var (_, output, _, _, _) = Results(
            request =>
                request.RequestUri?.AbsolutePath == $"/eval/runs/{RunId}/results" ? Json(WithMetrics()) : Json(Summary(RunStatus.Done)),
            RunId.ToString()
        );

        Assert.Contains("answer-time: 3 values, median 2.5s, p90 9.0s", output, StringComparison.Ordinal);
        Assert.Contains("retries: 0 values, median -, p90 -", output, StringComparison.Ordinal);
        Assert.DoesNotContain("turn-time", output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_finished_run_with_a_regression_summary_prints_what_run_wait_prints()
    {
        var withRegression = Failing(RunStatus.Done) with
        {
            MedianMs = 1200,
            P95Ms = 3000,
            Regression = new RegressionSummary
            {
                ComparedWith = "master",
                History = 3,
                Regressions = 0,
                New = 0,
                AlreadyBroken = 0,
                KnownFailures = 0,
                Fixed = 0,
                Unstable = 0,
                AgentErrors = 0,
            },
        };
        var (_, output, _, _, _) = Results(
            request => request.RequestUri?.AbsolutePath == $"/eval/runs/{RunId}" ? Json(Summary(RunStatus.Done)) : Json(withRegression),
            RunId.ToString()
        );

        Assert.Contains("compared with master", output, StringComparison.Ordinal);
        Assert.Contains("1 checks: 0 passed, 1 failed", output, StringComparison.Ordinal);
        Assert.Contains("turn time: median 1.2s, p95 3.0s", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Json_and_open_together_are_refused()
    {
        var (exit, _, _, api, _) = Results(Api(), RunId.ToString(), "--json", "--open");

        Assert.NotEqual(0, exit);
        Assert.Empty(api.Paths);
    }

    private static CheckRunResult Check(string key, bool passed, bool notJudged = false) =>
        new()
        {
            Key = key,
            Revision = 1,
            LatestRevision = 1,
            JudgedByModel = false,
            Definition = new TextCheck
            {
                Key = key,
                ScenarioKey = "s",
                Contains = ["x"],
            },
            Passed = passed,
            PassedFully = passed && !notJudged,
            PassRate = passed ? 1 : 0,
            PassThreshold = 1,
            Samples =
            [
                new CheckSampleResult
                {
                    Sample = 1,
                    Passed = passed,
                    NotJudged = notJudged,
                    Evidence = [],
                    Message = passed ? "ok" : "wrong",
                },
            ],
        };

    private static ScenarioRunResult Scenario(string key, SampleStatus sample, params CheckRunResult[] checks) =>
        new()
        {
            PassedFully = checks.Length > 0 && checks.All(check => check.PassedFully) && sample == SampleStatus.Done,
            Key = key,
            Tags = [],
            Revision = 1,
            DefinitionYaml = "",
            Samples =
            [
                new SampleResult
                {
                    Sample = 1,
                    Status = sample,
                    Error = sample == SampleStatus.Done ? null : "timeout",
                },
            ],
            Checks = checks,
        };

    [Fact]
    public void Failed_only_prints_what_did_not_pass_and_how_much_was_left_out()
    {
        var mixed = Failing(RunStatus.Done) with
        {
            Scenarios =
            [
                Scenario("all-good", SampleStatus.Done, Check("fine", passed: true), Check("also-fine", passed: true)),
                Scenario("mixed", SampleStatus.Done, Check("fine-too", passed: true), Check("broken", passed: false)),
                Scenario("unjudged", SampleStatus.Done, Check("maybe", passed: true, notJudged: true)),
                Scenario("silent", SampleStatus.Failed, Check("quiet", passed: true)),
            ],
        };
        var (_, output, _, _, _) = Results(
            request => request.RequestUri?.AbsolutePath == $"/eval/runs/{RunId}" ? Json(Summary(RunStatus.Done)) : Json(mixed),
            RunId.ToString(),
            "--failed-only"
        );

        Assert.Contains("not passed:", output, StringComparison.Ordinal);
        Assert.Contains("mixed / broken", output, StringComparison.Ordinal);
        Assert.Contains("unjudged / maybe", output, StringComparison.Ordinal);
        Assert.Contains("not judged: 1 of 1 samples", output, StringComparison.Ordinal);
        Assert.Contains("silent  sample 1: no answer: timeout", output, StringComparison.Ordinal);
        Assert.DoesNotContain("all-good", output, StringComparison.Ordinal);
        Assert.DoesNotContain("also-fine", output, StringComparison.Ordinal);
        Assert.DoesNotContain("mixed / fine-too", output, StringComparison.Ordinal);
        Assert.Contains(
            "left out: 4 passed checks (1 scenario passed entirely); the samples and checks totals above count the whole run",
            output,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void Without_failed_only_nothing_is_left_out_and_json_is_not_narrowed()
    {
        var passing = Failing(RunStatus.Done) with { Scenarios = [Scenario("all-good", SampleStatus.Done, Check("fine", passed: true))] };
        HttpResponseMessage answer(HttpRequestMessage request)
        {
            return request.RequestUri?.AbsolutePath == $"/eval/runs/{RunId}" ? Json(Summary(RunStatus.Done)) : Json(passing);
        }

        Assert.DoesNotContain("left out", Results(answer, RunId.ToString()).Output, StringComparison.Ordinal);
        var json = Results(answer, RunId.ToString(), "--failed-only", "--json").Output;
        Assert.Equal("fine", JsonSerializer.Deserialize<RunResults>(json, ContractJson.Options)?.Scenarios[0].Checks[0].Key);
    }

    [Fact]
    public void Failed_only_and_open_together_are_refused()
    {
        var (exit, _, _, api, _) = Results(Api(), RunId.ToString(), "--failed-only", "--open");

        Assert.NotEqual(0, exit);
        Assert.Empty(api.Paths);
    }

    [Fact]
    public void A_run_id_that_is_not_one_is_refused_before_any_request()
    {
        var (exit, _, _, api, _) = Results(Api(), "not-a-run");

        Assert.NotEqual(0, exit);
        Assert.Empty(api.Paths);
    }
}
