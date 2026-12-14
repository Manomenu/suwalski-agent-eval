using Suwageval.AgentSdk.Conversations;
using Suwageval.Contracts.Checks;

namespace Suwageval.Server.Verdicts;

internal sealed record CheckScope(IReadOnlyList<ConversationItem> Items, string Description)
{
    public static CheckScope Of(Trace trace, CheckWhere? where)
    {
        ArgumentNullException.ThrowIfNull(trace);
        var selector = where?.Turn ?? default;
        var description = new List<string>();
        IReadOnlyList<IReadOnlyList<ConversationItem>> turns;
        switch (selector.Kind)
        {
            case TurnSelectorKind.Last:
                turns = trace.Turns.Count == 0 ? [] : [trace.Turns[^1]];
                description.Add("in the last turn");
                break;
            case TurnSelectorKind.Number:
                turns = selector.Number <= trace.Turns.Count ? [trace.Turns[selector.Number - 1]] : [];
                description.Add(
                    selector.Number <= trace.Turns.Count
                        ? $"in turn {selector.Number}"
                        : $"in turn {selector.Number} (the agent produced {trace.Turns.Count})"
                );
                break;
            case TurnSelectorKind.Any:
            default:
                turns = trace.Turns;
                break;
        }

        var sequence = turns.SelectMany(turn => turn).ToList();
        var from = 0;
        var to = sequence.Count;
        if (where?.After is { } after)
        {
            var anchor = sequence.FindIndex(item => IsAnchor(item, after));
            from = anchor < 0 ? sequence.Count : anchor + 1;
            description.Add(anchor < 0 ? $"after {after} (which did not happen)" : $"after {after}");
        }
        if (where?.Before is { } before)
        {
            var anchor = sequence.FindLastIndex(item => IsAnchor(item, before));
            to = anchor < 0 ? 0 : anchor;
            description.Add(anchor < 0 ? $"before {before} (which did not happen)" : $"before {before}");
        }
        var items = from < to ? sequence.GetRange(from, to - from) : [];
        return new CheckScope(items, description.Count == 0 ? "" : " " + string.Join(", ", description));
    }

    public static IReadOnlyList<CheckScope> Spans(Trace trace, CheckWhere? where)
    {
        var scope = Of(trace, where);
        if (where?.During is not { } during)
        {
            return [scope];
        }
        var description = $"{scope.Description} while {during.Event}{(during.Data is { } data ? " " + data : "")} held";
        var spans = new List<CheckScope>();
        List<ConversationItem>? open = null;
        foreach (var item in scope.Items)
        {
            if (item is Event { } emitted && emitted.Type == during.Event)
            {
                if (open is not null)
                {
                    spans.Add(new CheckScope(open, description));
                }
                open = during.Data is not { } subset || JsonSubset.Contains(emitted.Data, subset) ? [] : null;
            }
            else
            {
                open?.Add(item);
            }
        }
        if (open is not null)
        {
            spans.Add(new CheckScope(open, description));
        }
        return spans;
    }

    private static bool IsAnchor(ConversationItem item, string name) =>
        item switch
        {
            ToolCall call => call.Name == name,
            Event emitted => emitted.Type == name,
            _ => false,
        };
}
