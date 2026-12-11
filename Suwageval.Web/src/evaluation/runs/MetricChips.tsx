import { Badge } from "@maniumek/suwfrontkit";

import type { Chip } from "./metrics";

export function MetricChips({ chips }: { chips: readonly Chip[] | undefined }) {
    if (chips === undefined || chips.length === 0) return null;
    return (
        <div className="flex flex-wrap gap-1.5">
            {chips.map((chip, index) => (
                <Badge key={index} variant={chip.over ? "danger" : "info"} className="normal-case">
                    {chip.text}
                </Badge>
            ))}
        </div>
    );
}
