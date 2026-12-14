import { ConversationItems } from "../../conversation/ConversationItems";
import type { ConversationItem } from "./api";
import { MetricChips } from "./MetricChips";
import type { SampleChips } from "./metrics";
import { simulationTurns } from "./simulation";

const NO_CHIPS: SampleChips = { before: new Map(), end: [] };

export function ConversationView({
    items,
    highlight,
    simulated = false,
    chips = NO_CHIPS,
}: {
    items: ConversationItem[];
    highlight: Set<string>;
    simulated?: boolean;
    chips?: SampleChips;
}) {
    if (items.length === 0) return <p className="text-muted-foreground">No output.</p>;
    const before = (offset: number) => (index: number) => <MetricChips chips={chips.before.get(offset + index)} />;
    const turns = simulated ? simulationTurns(items) : [items];
    const offsets = turns.map((_, index) => turns.slice(0, index).reduce((total, turn) => total + turn.length, 0));
    return (
        <div className="flex flex-col gap-4">
            {turns.map((turn, index) =>
                simulated ? (
                    <div key={index} className="flex flex-col gap-2.5">
                        <h5 className="text-base font-bold">Turn {index + 1}</h5>
                        <ConversationItems items={turn} highlight={highlight} simulatedUser before={before(offsets[index] ?? 0)} />
                    </div>
                ) : (
                    <ConversationItems key={index} items={turn} highlight={highlight} before={before(0)} />
                ),
            )}
            {chips.end.length > 0 && (
                <div className="flex flex-wrap items-center gap-2">
                    <span className="text-sm font-semibold text-muted-foreground">End of call</span>
                    <MetricChips chips={chips.end} />
                </div>
            )}
        </div>
    );
}
