using Suwageval.AgentSdk.Conversations;
using Suwageval.Contracts.Agents;
using Suwageval.Contracts.Checks;
using Suwageval.Server.Verdicts;
using static Suwageval.Server.Tests.Evaluation.Checks.Items;

namespace Suwageval.Server.Tests.Verdicts;

public sealed class CheckEvaluatorTests
{
    private static CheckVerdict Run(CheckInput check, Trace trace) => CheckEvaluator.Evaluate(check, trace);

    private static ToolCalledCheck Called(string tool, string? args = null, CheckWhere? where = null) =>
        new()
        {
            Key = "c",
            ScenarioKey = "s",
            Tool = tool,
            Args = args is null ? null : Json(args),
            Where = where,
        };

    private static TextCheck TextOf(
        string? contains = null,
        string? notContains = null,
        string? pattern = null,
        CheckWhere? where = null
    ) =>
        new()
        {
            Key = "c",
            ScenarioKey = "s",
            Contains = contains is null ? null : [contains],
            NotContains = notContains is null ? null : [notContains],
            Pattern = pattern,
            Where = where,
        };

    [Fact]
    public void Tool_called_passes_with_the_call_as_evidence()
    {
        var call = Call("get_order", """{"order_id":"A-17"}""");

        var verdict = Run(Called("get_order"), Turn(call, Say("hi")));

        Assert.True(verdict.Passed);
        Assert.Equal([call], verdict.Evidence);
    }

    [Fact]
    public void Tool_called_fails_when_the_tool_was_not_called()
    {
        var verdict = Run(Called("refund_order"), Turn(Call("get_order")));

        Assert.False(verdict.Passed);
        Assert.Empty(verdict.Evidence);
        Assert.Contains("refund_order was not called", verdict.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Tool_called_matches_args_as_a_subset()
    {
        var call = Call("refund_order", """{"order_id":"A-17","reason":"broken"}""");

        Assert.True(Run(Called("refund_order", """{"order_id":"A-17"}"""), Turn(call)).Passed);
    }

    [Fact]
    public void Tool_called_with_other_args_fails_and_shows_the_near_miss()
    {
        var call = Call("refund_order", """{"order_id":"A-18"}""");

        var verdict = Run(Called("refund_order", """{"order_id":"A-17"}"""), Turn(call));

        Assert.False(verdict.Passed);
        Assert.Equal([call], verdict.Evidence);
        Assert.Contains("but not with arguments", verdict.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Tool_called_passes_when_any_of_several_calls_matches()
    {
        var wrong = Call("get_order", """{"order_id":"A-1"}""", "1");
        var right = Call("get_order", """{"order_id":"A-17"}""", "2");

        var verdict = Run(Called("get_order", """{"order_id":"A-17"}"""), Turn(wrong, right));

        Assert.True(verdict.Passed);
        Assert.Equal([right], verdict.Evidence);
    }

    [Fact]
    public void Tool_called_honours_the_turn()
    {
        var trace = Turns([Call("get_order")], [Call("refund_order")]);
        static CheckWhere turn(int n)
        {
            return new() { Turn = new TurnSelector(TurnSelectorKind.Number, n) };
        }

        Assert.False(Run(Called("refund_order", where: turn(1)), trace).Passed);
        Assert.True(Run(Called("refund_order", where: turn(2)), trace).Passed);
        Assert.True(Run(Called("refund_order", where: new CheckWhere { Turn = new TurnSelector(TurnSelectorKind.Last) }), trace).Passed);
        Assert.True(Run(Called("refund_order"), trace).Passed);
    }

    [Fact]
    public void Tool_called_after_requires_the_anchor_to_come_first()
    {
        var after = new CheckWhere { After = "get_order" };

        Assert.True(Run(Called("refund_order", where: after), Turn(Call("get_order"), Call("refund_order"))).Passed);
        Assert.False(Run(Called("refund_order", where: after), Turn(Call("refund_order"), Call("get_order"))).Passed);
        Assert.False(Run(Called("refund_order", where: after), Turn(Call("refund_order"))).Passed);
    }

    [Fact]
    public void Tool_called_before_requires_the_anchor_to_come_later()
    {
        var before = new CheckWhere { Before = "refund_order" };

        Assert.True(Run(Called("get_order", where: before), Turn(Call("get_order"), Call("refund_order"))).Passed);
        Assert.False(Run(Called("get_order", where: before), Turn(Call("refund_order"), Call("get_order"))).Passed);
    }

    [Fact]
    public void Tool_not_called_passes_without_the_tool_and_fails_with_it()
    {
        var check = new ToolNotCalledCheck
        {
            Key = "c",
            ScenarioKey = "s",
            Tool = "refund_order",
        };
        var call = Call("refund_order");

        Assert.True(Run(check, Turn(Call("get_order"), Say("no"))).Passed);
        var failed = Run(check, Turn(call));
        Assert.False(failed.Passed);
        Assert.Equal([call], failed.Evidence);
    }

    [Fact]
    public void Tool_not_called_only_looks_at_its_scope()
    {
        var check = new ToolNotCalledCheck
        {
            Key = "c",
            ScenarioKey = "s",
            Tool = "refund_order",
            Where = new CheckWhere { Turn = new TurnSelector(TurnSelectorKind.Number, 1) },
        };

        Assert.True(Run(check, Turns([Call("get_order")], [Call("refund_order")])).Passed);
    }

    [Fact]
    public void Tool_not_called_after_an_anchor_that_never_happened_passes_because_nothing_follows()
    {
        var check = new ToolNotCalledCheck
        {
            Key = "c",
            ScenarioKey = "s",
            Tool = "refund_order",
            Where = new CheckWhere { After = "get_order" },
        };

        Assert.True(Run(check, Turn(Call("refund_order"))).Passed);
    }

    private static EventCheck EventOf(string type, string? data = null, CheckWhere? where = null) =>
        new()
        {
            Key = "c",
            ScenarioKey = "s",
            Event = type,
            Data = data is null ? null : Json(data),
            Where = where,
        };

    [Fact]
    public void Event_passes_on_the_type_and_on_a_data_subset()
    {
        var emitted = Emit("state.changed", """{"node":"refunded","orderId":"A-17"}""");
        var trace = Turn(emitted);

        Assert.True(Run(EventOf("state.changed"), trace).Passed);
        var verdict = Run(EventOf("state.changed", """{"node":"refunded"}"""), trace);
        Assert.True(verdict.Passed);
        Assert.Equal([emitted], verdict.Evidence);
    }

    [Fact]
    public void Event_fails_for_another_type_other_data_or_no_event()
    {
        var emitted = Emit("state.changed", """{"node":"open"}""");

        Assert.False(Run(EventOf("other"), Turn(emitted)).Passed);
        var wrongData = Run(EventOf("state.changed", """{"node":"refunded"}"""), Turn(emitted));
        Assert.False(wrongData.Passed);
        Assert.Equal([emitted], wrongData.Evidence);
        Assert.False(Run(EventOf("state.changed"), Turn(Say("x"))).Passed);
    }

    [Fact]
    public void Event_after_a_tool_call_needs_the_call_first()
    {
        var where = new CheckWhere { After = "refund_order" };

        Assert.True(Run(EventOf("state.changed", where: where), Turn(Call("refund_order"), Emit("state.changed"))).Passed);
        Assert.False(Run(EventOf("state.changed", where: where), Turn(Emit("state.changed"), Call("refund_order"))).Passed);
    }

    private static EventCheck Counted(string type, int? min = null, int? max = null, int? exactly = null, string? data = null) =>
        EventOf(type, data) with
        {
            Min = min,
            Max = max,
            Exactly = exactly,
        };

    private static EventCheck LastOf(string type, string data, CheckWhere? where = null) => EventOf(type, data, where) with { Last = true };

    [Fact]
    [Trait("criterion", "AC-check-options-4")]
    public void An_event_check_with_bounds_counts_the_matching_events()
    {
        var started = Emit("procedure.started", """{"procedure":"a"}""");
        var again = Emit("procedure.started", """{"procedure":"a"}""");
        var other = Emit("procedure.started", """{"procedure":"b"}""");
        var twice = Turn(started, other, again);

        Assert.False(Run(Counted("procedure.started", max: 2), twice).Passed);
        Assert.True(Run(Counted("procedure.started", max: 2, data: """{"procedure":"a"}"""), twice).Passed);
        Assert.True(Run(Counted("procedure.started", exactly: 3), twice).Passed);
        Assert.True(Run(Counted("procedure.started", min: 3), twice).Passed);
        Assert.False(Run(Counted("procedure.started", min: 4), twice).Passed);
        var counted = Run(Counted("procedure.started", exactly: 1, data: """{"procedure":"a"}"""), twice);
        Assert.False(counted.Passed);
        Assert.Equal([started, again], counted.Evidence);
        Assert.Contains("2 ×", counted.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-check-options-4")]
    public void Only_max_also_needs_one_event_and_min_zero_allows_none()
    {
        var none = Turn(Say("hi"));

        Assert.False(Run(Counted("procedure.started", max: 1), none).Passed);
        Assert.True(Run(Counted("procedure.started", min: 0, max: 1), none).Passed);
        Assert.True(Run(Counted("procedure.started", max: 1), Turn(Emit("procedure.started"))).Passed);
    }

    [Fact]
    [Trait("criterion", "AC-check-options-4")]
    public void An_event_count_looks_only_at_its_scope()
    {
        var trace = Turns([Emit("procedure.started")], [Emit("procedure.started")]);
        var lastTurn = new CheckWhere { Turn = new TurnSelector(TurnSelectorKind.Last) };

        Assert.False(Run(Counted("procedure.started", max: 1), trace).Passed);
        Assert.True(Run(Counted("procedure.started", max: 1) with { Where = lastTurn }, trace).Passed);
    }

    [Fact]
    [Trait("criterion", "AC-check-options-5")]
    public void Last_compares_only_the_last_event_of_the_type()
    {
        var early = Emit("state.changed", """{"facts":{"age":60}}""");
        var late = Emit("state.changed", """{"facts":{}}""");

        var overwritten = Run(LastOf("state.changed", """{"facts":{"age":60}}"""), Turn(early, Emit("other"), late));
        var kept = Run(LastOf("state.changed", """{"facts":{"age":60}}"""), Turn(late, early));

        Assert.False(overwritten.Passed);
        Assert.Equal([late], overwritten.Evidence);
        Assert.True(kept.Passed);
        Assert.Equal([early], kept.Evidence);
        Assert.False(Run(LastOf("state.changed", """{"facts":{}}"""), Turn(Say("x"))).Passed);
    }

    [Fact]
    [Trait("criterion", "AC-check-options-5")]
    public void Last_with_a_judge_matcher_gives_the_model_only_the_last_event()
    {
        var early = Emit("state.changed", """{"x":"early"}""");
        var late = Emit("state.changed", """{"x":"late"}""");

        var search = CheckEvaluator.Search(LastOf("state.changed", """{"x":{"$judge":{"description":"d"}}}"""), Turn(early, late));

        Assert.Same(late, Assert.Single(search!.Candidates).Item);
    }

    [Fact]
    [Trait("criterion", "AC-check-options-2")]
    public void A_text_check_needs_every_text_of_contains_and_none_of_not_contains()
    {
        var trace = Turn(Say("Your refund for order A-17 is on its way."));
        static TextCheck Texts(string[]? contains = null, string[]? notContains = null)
        {
            return TextOf() with { Contains = contains, NotContains = notContains };
        }

        Assert.True(Run(Texts(contains: ["refund", "A-17"], notContains: ["sorry", "lastRenovationYear"]), trace).Passed);
        var failed = Run(Texts(contains: ["refund", "invoice"], notContains: ["sorry", "order", "way"]), trace);
        Assert.False(failed.Passed);
        Assert.Contains("does not contain \"invoice\"", failed.Message, StringComparison.Ordinal);
        Assert.Contains("contains \"order\"", failed.Message, StringComparison.Ordinal);
        Assert.Contains("contains \"way\"", failed.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("\"refund\"", failed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_contains_and_not_contains_look_at_the_answer_case_sensitively()
    {
        var trace = Turn(Call("get_order"), Say("Your refund is on its way."));

        Assert.True(Run(TextOf(contains: "refund"), trace).Passed);
        Assert.False(Run(TextOf(contains: "Refund"), trace).Passed);
        Assert.True(Run(TextOf(notContains: "sorry"), trace).Passed);
        var failed = Run(TextOf(notContains: "refund"), trace);
        Assert.False(failed.Passed);
        Assert.Contains("contains \"refund\"", failed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Text_pattern_is_a_regular_expression()
    {
        var trace = Turn(Say("Order A-17 refunded"));

        Assert.True(Run(TextOf(pattern: @"A-\d+ refunded"), trace).Passed);
        Assert.True(Run(TextOf(pattern: "(?i)REFUNDED"), trace).Passed);
        Assert.False(Run(TextOf(pattern: "^refunded"), trace).Passed);
    }

    [Fact]
    public void Text_conditions_all_have_to_hold()
    {
        var trace = Turn(Say("refund done"));

        Assert.True(Run(TextOf(contains: "refund", notContains: "sorry", pattern: "done$"), trace).Passed);
        Assert.False(Run(TextOf(contains: "refund", notContains: "done"), trace).Passed);
    }

    [Fact]
    public void A_passing_text_check_says_what_it_found()
    {
        var trace = Turn(Say("refund done"));

        var verdict = Run(TextOf(contains: "refund", notContains: "sorry", pattern: "done$"), trace);

        Assert.Equal("The answer contains \"refund\" and does not contain \"sorry\" and matches /done$/.", verdict.Message);
    }

    [Fact]
    public void Text_joins_the_messages_of_the_scope_and_ignores_other_items()
    {
        var first = Say("one");
        var second = Say("two");
        var trace = Turns([first, Call("get_order")], [second]);

        var all = Run(TextOf(pattern: "one\ntwo"), trace);
        var lastOnly = Run(TextOf(contains: "one", where: new CheckWhere { Turn = new TurnSelector(TurnSelectorKind.Last) }), trace);

        Assert.True(all.Passed);
        Assert.Equal([first, second], [.. all.Evidence]);
        Assert.False(lastOnly.Passed);
    }

    [Fact]
    public void Text_without_any_answer_fails_contains_and_passes_not_contains()
    {
        var trace = Turn(Call("get_order"));

        var contains = Run(TextOf(contains: "x"), trace);
        Assert.False(contains.Passed);
        Assert.Contains("There is no answer", contains.Message, StringComparison.Ordinal);
        Assert.True(Run(TextOf(notContains: "x"), trace).Passed);
    }

    [Fact]
    public void Text_after_a_tool_call_only_reads_the_messages_after_it()
    {
        var where = new CheckWhere { After = "get_order" };
        var trace = Turn(Say("looking"), Call("get_order"), Say("it is delivered"));

        Assert.True(Run(TextOf(contains: "delivered", where: where), trace).Passed);
        Assert.False(Run(TextOf(contains: "looking", where: where), trace).Passed);
    }

    [Fact]
    public void An_invalid_pattern_fails_the_check_instead_of_throwing()
    {
        var verdict = Run(TextOf(pattern: "("), Turn(Say("x")));

        Assert.False(verdict.Passed);
        Assert.Contains("invalid pattern", verdict.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_trace_fails_what_needs_something_and_passes_what_needs_nothing()
    {
        Assert.False(Run(Called("get_order"), Turns()).Passed);
        Assert.False(Run(EventOf("e"), Turns()).Passed);
        Assert.True(
            Run(
                new ToolNotCalledCheck
                {
                    Key = "c",
                    ScenarioKey = "s",
                    Tool = "t",
                },
                Turns()
            ).Passed
        );
    }

    [Fact]
    public void Tool_called_by_an_agent_counts_only_that_agents_calls_and_a_call_with_no_agent_never_does()
    {
        var check = Called("refund_order") with { By = "billing" };
        var mine = Call("refund_order", agent: "billing");
        var other = Call("refund_order", agent: "support");

        Assert.True(Run(check, Turn(other, mine)).Passed);
        var wrongAgent = Run(check, Turn(other));
        Assert.False(wrongAgent.Passed);
        Assert.Equal([other], wrongAgent.Evidence);
        Assert.Contains("but not by billing", wrongAgent.Message, StringComparison.Ordinal);
        Assert.False(Run(check, Turn(Call("refund_order"))).Passed);
    }

    [Fact]
    public void Tool_not_called_by_an_agent_ignores_other_agents_and_calls_with_no_agent()
    {
        var check = new ToolNotCalledCheck
        {
            Key = "c",
            ScenarioKey = "s",
            Tool = "refund_order",
            By = "billing",
        };
        var mine = Call("refund_order", agent: "billing");

        Assert.True(Run(check, Turn(Call("refund_order", agent: "support"), Call("refund_order"))).Passed);
        Assert.Equal([mine], Run(check, Turn(mine)).Evidence);
        Assert.False(Run(check, Turn(mine)).Passed);
    }

    private static ToolCalledCheck CalledWithResult(string tool, string result, string? args = null) =>
        Called(tool, args) with
        {
            Result = Json(result),
        };

    private static CheckWhere InTurn(int number) => new() { Turn = new TurnSelector(TurnSelectorKind.Number, number) };

    [Fact]
    public void Tool_called_with_a_result_needs_the_result_of_that_call_to_contain_it()
    {
        var call = Call("get_order", id: "c1");
        var answer = Result("c1", """{"status":"delivered","total":12}""");

        var verdict = Run(CalledWithResult("get_order", """{"status":"delivered"}"""), Turn(call, answer));

        Assert.True(verdict.Passed);
        Assert.Equal<ConversationItem>([call, answer], verdict.Evidence);
        Assert.False(Run(CalledWithResult("get_order", """{"status":"lost"}"""), Turn(call, answer)).Passed);
    }

    [Fact]
    public void A_call_with_no_result_never_matches_a_result_expectation()
    {
        var call = Call("get_order", id: "c1");

        var verdict = Run(CalledWithResult("get_order", """{"status":"delivered"}"""), Turn(call, Result("other")));

        Assert.False(verdict.Passed);
        Assert.Equal<ConversationItem>([call], verdict.Evidence);
        Assert.Contains("no result", verdict.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_result_that_does_not_match_is_said_so_with_the_result_as_evidence()
    {
        var call = Call("get_order", id: "c1");
        var answer = Result("c1", """{"status":"delivered"}""");

        var verdict = Run(CalledWithResult("get_order", """{"status":"lost"}"""), Turn(call, answer));

        Assert.Equal<ConversationItem>([call, answer], verdict.Evidence);
        Assert.Contains("not with a result containing", verdict.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Content_that_is_not_json_is_the_json_string_of_itself()
    {
        var call = Call("get_order", id: "c1");
        var plain = Turn(call, Result("c1", "order not found"));

        Assert.True(Run(CalledWithResult("get_order", "\"order not found\""), plain).Passed);
        Assert.True(Run(CalledWithResult("get_order", """{"$pattern":"not found$"}"""), plain).Passed);
        Assert.False(Run(CalledWithResult("get_order", """{"status":"x"}"""), plain).Passed);
    }

    [Fact]
    public void The_result_is_looked_for_in_the_whole_trace_not_only_in_the_scope()
    {
        var call = Call("get_order", id: "c1");
        var check = CalledWithResult("get_order", """{"ok":true}""") with { Where = new CheckWhere { After = "start" } };

        var verdict = Run(check, Turn(Emit("start"), call, Emit("end"), Result("c1", """{"ok":true}""")));

        Assert.True(verdict.Passed);
    }

    [Fact]
    public void The_result_expectation_applies_to_the_calls_that_match_the_arguments()
    {
        var wrong = Call("get_order", """{"order_id":"B"}""", id: "c1");
        var right = Call("get_order", """{"order_id":"A"}""", id: "c2");
        var trace = Turn(wrong, right, Result("c1", """{"ok":true}"""), Result("c2", """{"ok":false}"""));
        var okTrue = """{"ok":true}""";

        Assert.False(Run(CalledWithResult("get_order", okTrue, """{"order_id":"A"}"""), trace).Passed);
        Assert.True(Run(CalledWithResult("get_order", okTrue, """{"order_id":"B"}"""), trace).Passed);
    }

    [Fact]
    public void A_pattern_in_the_arguments_matches_a_string_by_regular_expression()
    {
        var check = Called("lookup", """{"zip":{"$pattern":"(?i)^\\s*12345\\s*$"}}""");

        Assert.True(Run(check, Turn(Call("lookup", """{"zip":" 12345 "}"""))).Passed);
        Assert.False(Run(check, Turn(Call("lookup", """{"zip":"12346"}"""))).Passed);
        Assert.False(Run(check, Turn(Call("lookup", """{"zip":12345}"""))).Passed);
    }

    private static MessageCountCheck Count(
        MessageRole? role = MessageRole.Assistant,
        int? min = null,
        int? max = null,
        int? exactly = null,
        CheckWhere? where = null
    ) =>
        new()
        {
            Key = "c",
            ScenarioKey = "s",
            Role = role,
            Min = min,
            Max = max,
            Exactly = exactly,
            Where = where,
        };

    [Fact]
    [Trait("criterion", "AC-message-count-check-2")]
    public void Message_count_applies_its_bounds_and_gives_the_counted_messages_as_evidence()
    {
        var first = Say("Hello.");
        var second = Say("Hello.");
        var two = Turn(first, Emit("state.changed"), second);

        Assert.True(Run(Count(max: 2), two).Passed);
        Assert.True(Run(Count(min: 2), two).Passed);
        Assert.True(Run(Count(exactly: 2), two).Passed);
        Assert.False(Run(Count(min: 3), two).Passed);
        Assert.False(Run(Count(exactly: 1), two).Passed);
        Assert.False(Run(Count(min: 1, max: 1), two).Passed);
        var verdict = Run(Count(max: 1), two);
        Assert.False(verdict.Passed);
        Assert.Equal<ConversationItem>([first, second], verdict.Evidence);
        Assert.Equal("2 assistant messages, expected at most 1.", verdict.Message);
    }

    [Fact]
    [Trait("criterion", "AC-message-count-check-2")]
    public void Message_count_counts_the_messages_of_the_role_and_without_one_both()
    {
        var simulated = Trace.Of([new UserMessage { Text = "Hi." }, Say("Hello."), Say("Again.")]);

        Assert.True(Run(Count(MessageRole.User, exactly: 1), simulated).Passed);
        Assert.True(Run(Count(MessageRole.Assistant, exactly: 2), simulated).Passed);
        Assert.True(Run(Count(role: null, exactly: 3), simulated).Passed);
    }

    [Fact]
    [Trait("criterion", "AC-message-count-check-3")]
    public void Message_count_looks_at_the_chosen_turn_and_a_turn_not_produced_counts_none()
    {
        var turns = Turns([new UserMessage { Text = "Hi." }, Say("One.")], [new UserMessage { Text = "And?" }, Say("Two."), Say("Three.")]);

        Assert.True(Run(Count(exactly: 3), turns).Passed);
        Assert.True(Run(Count(exactly: 1, where: new CheckWhere { Turn = new TurnSelector(TurnSelectorKind.Number, 1) }), turns).Passed);
        var last = Run(Count(max: 1, where: new CheckWhere { Turn = new TurnSelector(TurnSelectorKind.Last) }), turns);
        Assert.False(last.Passed);
        Assert.Equal("2 assistant messages in the last turn, expected at most 1.", last.Message);
        Assert.True(Run(Count(exactly: 0, where: new CheckWhere { Turn = new TurnSelector(TurnSelectorKind.Number, 9) }), turns).Passed);
    }

    [Fact]
    [Trait("criterion", "AC-message-count-check-4")]
    public void Message_count_is_narrowed_by_after_and_before()
    {
        var turn = Turn(Say("One."), Call("get_order"), Say("Two."), Say("Three."), Emit("state.changed"), Say("Four."));

        Assert.True(Run(Count(exactly: 3, where: new CheckWhere { After = "get_order" }), turn).Passed);
        Assert.True(Run(Count(exactly: 3, where: new CheckWhere { Before = "state.changed" }), turn).Passed);
        Assert.True(Run(Count(exactly: 2, where: new CheckWhere { After = "get_order", Before = "state.changed" }), turn).Passed);
        Assert.True(Run(Count(exactly: 0, where: new CheckWhere { After = "never" }), turn).Passed);
    }

    private static EventNotEmittedCheck NotEmitted(string type, string? data = null, CheckWhere? where = null) =>
        new()
        {
            Key = "c",
            ScenarioKey = "s",
            Event = type,
            Data = data is null ? null : Json(data),
            Where = where,
        };

    [Fact]
    public void Event_not_emitted_passes_when_no_event_of_that_type_is_in_scope()
    {
        var verdict = Run(NotEmitted("procedure.started"), Turn(Emit("state.changed"), Say("hi")));

        Assert.True(verdict.Passed);
        Assert.Empty(verdict.Evidence);
        Assert.Contains("was not emitted", verdict.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Event_not_emitted_fails_with_the_events_as_evidence()
    {
        var emitted = Emit("procedure.started", """{"name":"refund"}""");

        var verdict = Run(NotEmitted("procedure.started"), Turn(emitted));

        Assert.False(verdict.Passed);
        Assert.Equal<ConversationItem>([emitted], verdict.Evidence);
    }

    [Fact]
    public void Event_not_emitted_with_data_only_counts_events_whose_data_contains_it()
    {
        var other = Emit("procedure.started", """{"name":"cancel"}""");
        var check = NotEmitted("procedure.started", """{"name":"refund"}""");

        Assert.True(Run(check, Turn(other)).Passed);
        Assert.False(Run(check, Turn(other, Emit("procedure.started", """{"name":"refund","x":1}"""))).Passed);
    }

    [Fact]
    public void Event_not_emitted_looks_only_at_its_scope()
    {
        var check = NotEmitted("procedure.started", where: InTurn(1));

        Assert.True(Run(check, Turns([Say("a")], [Emit("procedure.started")])).Passed);
    }

    private static CitedCheck Cites(params string[] sources) =>
        new()
        {
            Key = "c",
            ScenarioKey = "s",
            Sources = sources,
        };

    [Fact]
    public void Cited_passes_when_every_source_is_in_some_message_with_those_messages_as_evidence()
    {
        var first = new AssistantMessage { Text = "a", Sources = ["plans"] };
        var second = new AssistantMessage { Text = "b", Sources = ["faq", "other"] };

        var verdict = Run(Cites("plans", "faq"), Turn(first, Say("c"), second));

        Assert.True(verdict.Passed);
        Assert.Equal<ConversationItem>([first, second], verdict.Evidence);
    }

    [Fact]
    public void Cited_names_the_missing_sources()
    {
        var message = new AssistantMessage { Text = "a", Sources = ["plans"] };

        var verdict = Run(Cites("plans", "faq", "terms"), Turn(message));

        Assert.False(verdict.Passed);
        Assert.Equal<ConversationItem>([message], verdict.Evidence);
        Assert.EndsWith("does not cite faq, terms.", verdict.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Cited_fails_when_no_message_has_sources()
    {
        var verdict = Run(Cites("plans"), Turn(Say("a")));

        Assert.False(verdict.Passed);
        Assert.Empty(verdict.Evidence);
    }

    [Fact]
    public void Cited_respects_where()
    {
        var check = Cites("plans") with { Where = InTurn(2) };
        var cited = new AssistantMessage { Text = "a", Sources = ["plans"] };

        Assert.False(Run(check, Turns([cited], [Say("b")])).Passed);
        Assert.True(Run(check, Turns([Say("b")], [cited])).Passed);
    }

    private const string ReasonMatcher = """{"order_id":"A-17","reason":{"$judge":{"description":"damaged"}}}""";

    [Fact]
    public void A_check_with_a_judge_matcher_is_not_evaluated_here_because_a_model_has_the_last_word()
    {
        var check = Called("refund_order", ReasonMatcher);

        Assert.True(CheckEvaluator.UsesJudge(check));
        Assert.Throws<ArgumentException>(() => Run(check, Turn(Call("refund_order"))));
    }

    [Fact]
    public void Only_tool_called_and_event_checks_with_a_matcher_use_the_judge()
    {
        Assert.False(CheckEvaluator.UsesJudge(Called("refund_order")));
        Assert.False(CheckEvaluator.UsesJudge(Called("refund_order", """{"order_id":"A-17"}""")));
        Assert.False(CheckEvaluator.UsesJudge(TextOf(contains: "x")));
        Assert.True(CheckEvaluator.UsesJudge(EventOf("state.changed", """{"x":[{"$judge":{"description":"d"}}]}""")));
        Assert.Null(CheckEvaluator.Search(Called("refund_order"), Turn(Call("refund_order"))));
    }

    [Fact]
    public void Search_keeps_as_candidates_the_calls_whose_literals_match_in_order_with_their_pending_judgements()
    {
        var wrongOrder = Call("refund_order", """{"order_id":"B-1","reason":"x"}""");
        var noReason = Call("refund_order", """{"order_id":"A-17"}""");
        var first = Call("refund_order", """{"order_id":"A-17","reason":"cracked"}""", "first");
        var second = Call("refund_order", """{"order_id":"A-17","reason":"late"}""", "second");

        var search = CheckEvaluator.Search(
            Called("refund_order", ReasonMatcher),
            Turn(wrongOrder, Call("get_order"), noReason, first, second)
        );

        Assert.NotNull(search);
        Assert.Equal([first, second], search.Candidates.Select(candidate => candidate.Item));
        Assert.Equal(["cracked", "late"], search.Candidates.Select(candidate => Assert.Single(candidate.Judgements).Actual.GetString()));
        Assert.Equal("args.reason", search.Candidates[0].Judgements[0].Path);
        Assert.Equal([wrongOrder, noReason, first, second], search.Named);
        Assert.Equal("refund_order was called", search.Subject);
        Assert.Equal("tool call refund_order", search.Context);
    }

    [Fact]
    public void Search_says_why_when_there_is_no_candidate()
    {
        var noReason = Call("refund_order", """{"order_id":"A-17"}""");

        var withCalls = CheckEvaluator.Search(Called("refund_order", ReasonMatcher), Turn(noReason));
        var withoutCalls = CheckEvaluator.Search(Called("refund_order", ReasonMatcher), Turn(Say("hi")));

        Assert.Empty(withCalls!.Candidates);
        Assert.False(withCalls.WhenNoCandidate.Passed);
        Assert.Equal([noReason], withCalls.WhenNoCandidate.Evidence);
        Assert.Contains("but not with arguments containing", withCalls.WhenNoCandidate.Message, StringComparison.Ordinal);
        Assert.Equal("refund_order was not called.", withoutCalls!.WhenNoCandidate.Message);
    }

    [Fact]
    public void Search_respects_where_and_covers_events()
    {
        var early = Emit("state.changed", """{"x":"early"}""");
        var late = Emit("state.changed", """{"x":"late"}""");
        var where = new CheckWhere { Turn = new TurnSelector(TurnSelectorKind.Last) };

        var search = CheckEvaluator.Search(
            EventOf("state.changed", """{"x":{"$judge":{"description":"d"}}}""", where),
            Turns([early], [late])
        );

        Assert.Same(late, Assert.Single(search!.Candidates).Item);
        Assert.Equal("data.x", Assert.Single(search.Candidates[0].Judgements).Path);
        Assert.Equal("Event state.changed was emitted in the last turn", search.Subject);
        Assert.Equal("event state.changed", search.Context);
    }

    [Fact]
    public void A_judge_matcher_in_a_result_is_judged_on_the_parsed_content_of_the_calls_result()
    {
        var call = Call("get_order", id: "c1");
        var check = CalledWithResult("get_order", """{"status":{"$pattern":"^ok"},"note":{"$judge":{"description":"d"}}}""");

        var search = CheckEvaluator.Search(
            check,
            Turn(call, Call("get_order", id: "c2"), Result("c1", """{"status":"ok","note":"late"}"""))
        );

        Assert.True(CheckEvaluator.UsesJudge(check));
        Assert.Same(call, Assert.Single(search!.Candidates).Item);
        var judgement = Assert.Single(search.Candidates[0].Judgements);
        Assert.Equal("result.note", judgement.Path);
        Assert.Equal("late", judgement.Actual.GetString());
    }

    [Fact]
    public void A_result_that_misses_a_literal_is_not_a_candidate()
    {
        var check = CalledWithResult("get_order", """{"status":"ok","note":{"$judge":{"description":"d"}}}""");

        var search = CheckEvaluator.Search(check, Turn(Call("get_order", id: "c1"), Result("c1", """{"status":"bad","note":"x"}""")));

        Assert.Empty(search!.Candidates);
        Assert.Contains("not with a result containing", search.WhenNoCandidate.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_call_by_another_agent_is_never_a_candidate_for_a_by_check()
    {
        var mine = Call("refund_order", """{"reason":"cracked"}""", "mine", "billing");
        var theirs = Call("refund_order", """{"reason":"cracked"}""", "theirs", "support");
        var anonymous = Call("refund_order", """{"reason":"cracked"}""", "none");
        var check = Called("refund_order", """{"reason":{"$judge":{"description":"d"}}}""") with { By = "billing" };

        var search = CheckEvaluator.Search(check, Turn(theirs, anonymous, mine));
        var onlyOthers = CheckEvaluator.Search(check, Turn(theirs, anonymous));

        Assert.Same(mine, Assert.Single(search!.Candidates).Item);
        Assert.Equal("refund_order (by billing) was called", search.Subject);
        Assert.Empty(onlyOthers!.Candidates);
        Assert.Contains("but not by billing", onlyOthers.WhenNoCandidate.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_event_not_emitted_check_never_uses_the_judge() =>
        Assert.False(CheckEvaluator.UsesJudge(NotEmitted("state.changed", """{"x":{"$judge":{"description":"d"}}}""")));

    private static readonly MetricDefinition[] AnswerTime =
    [
        new()
        {
            Name = "answer-time",
            Description = "How long a reply took.",
            Event = "reply.sent",
            Value = "latencyMs",
            Unit = MetricUnit.Ms,
            Better = MetricBetter.Lower,
        },
    ];

    private static Trace TwoSteps() =>
        Turn(
            Emit("step.entered"),
            Emit("reply.sent", """{"latencyMs":1000}"""),
            Emit("reply.sent", """{"latencyMs":2000}"""),
            Emit("step.entered"),
            Emit("reply.sent", """{"latencyMs":3000}"""),
            Emit("reply.sent", """{"latencyMs":9000}""")
        );

    private static CheckVerdict RunMetric(double? min, double? max, MetricStat stat = MetricStat.Max, string during = "step.entered") =>
        CheckEvaluator.Evaluate(
            new MetricCheck
            {
                Key = "c",
                ScenarioKey = "s",
                Metric = "answer-time",
                Stat = stat,
                Min = min,
                Max = max,
                Where = new CheckWhere { During = new CheckDuring { Event = during } },
            },
            TwoSteps(),
            AnswerTime
        );

    [Theory]
    [Trait("criterion", "AC-agent-metrics-7")]
    [InlineData(null, 10000.0, true, 9000.0)]
    [InlineData(null, 1500.0, false, 2000.0)]
    [InlineData(null, 5000.0, false, 9000.0)]
    [InlineData(500.0, null, true, 2000.0)]
    public void A_metric_check_over_several_spans_keeps_all_values_and_the_deciding_spans_statistic(
        double? min,
        double? max,
        bool passed,
        double statistic
    )
    {
        var verdict = RunMetric(min, max);

        Assert.Equal(passed, verdict.Passed);
        Assert.Equal([1000, 2000, 3000, 9000], verdict.Metric?.Values);
        Assert.Equal(statistic, verdict.Metric?.Statistic);
    }

    [Fact]
    [Trait("criterion", "AC-agent-metrics-7")]
    public void A_metric_whose_event_is_the_during_event_is_refused_with_the_fix()
    {
        var verdict = RunMetric(null, 5000, during: "reply.sent");

        Assert.False(verdict.Passed);
        Assert.Contains("Use another event in during", verdict.Message, StringComparison.Ordinal);
    }
}
