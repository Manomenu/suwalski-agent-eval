import { Badge, formatPercent, Paper } from "@maniumek/suwfrontkit";

import { InfoPopover } from "../../help/InfoPopover";
import type { RunMetric } from "./api";
import { boundLabel } from "../../format/metricScale";
import { judgements, type MetricCheck } from "./metrics";
import { OutOfBoundsChart } from "./OutOfBoundsChart";

const JUDGES =
    "Metric checks that failed in at least one sample. A check judges each sample on its own: the median, P90 or max of that sample's values, as the check says, must stay within its bound.";
const READ =
    "One row per sample, every dot one value. The tick above a row is that sample's statistic: green within the bound, red over it. Dashed: the check's bound. Thin grey lines: the whole run's median and P90, for comparison.";

const plural = (count: number) => `${String(count)} METRIC ${count === 1 ? "CHECK" : "CHECKS"}`;

function CheckBlock({ entry, metrics }: { entry: MetricCheck; metrics: readonly RunMetric[] }) {
    const { check } = entry;
    const rows = judgements(check);
    const unit = rows[0]?.unit ?? "ms";
    const figures = metrics.find((metric) => metric.name === entry.metric);
    const within = rows.filter((row) => row.passed).length;
    const required = check.passThreshold === 1 ? "all required" : `${formatPercent(check.passThreshold)} required`;
    return (
        <Paper className="flex flex-col gap-3 p-4">
            <div className="flex flex-wrap items-center gap-3">
                <Badge variant={check.passed ? "success" : "danger"}>{check.passed ? "PASSED" : "FAILED"}</Badge>
                <h4 className="wrap-key text-lg font-bold">{entry.scenarioKey}</h4>
                <span className="text-sm text-muted-foreground">{check.key}</span>
                <Badge variant="neutral" className="normal-case">{`${entry.metric} ${boundLabel(entry, unit)}`}</Badge>
                <span className="text-muted-foreground">{`${String(within)} of ${String(rows.length)} samples within the bound, ${required}`}</span>
            </div>
            <OutOfBoundsChart unit={unit} rows={rows} runMedian={figures?.median ?? null} runP90={figures?.p90 ?? null} />
        </Paper>
    );
}

export function OutOfBounds({
    checks,
    metrics,
    hidePassed,
}: {
    checks: readonly MetricCheck[];
    metrics: readonly RunMetric[];
    hidePassed: boolean;
}) {
    const failed = checks.filter((entry) => !entry.check.passed);
    const passed = checks.filter((entry) => entry.check.passed);
    if (failed.length === 0) return null;
    return (
        <Paper role="region" aria-label="Out of bounds" className="flex flex-col gap-3 border-destructive">
            <div className="flex flex-wrap items-center gap-3">
                <h3 className="text-[22px] font-bold">Out of bounds</h3>
                <InfoPopover about="Out of bounds">
                    <p>{JUDGES}</p>
                    <p className="text-xs text-muted-foreground">{READ}</p>
                </InfoPopover>
                <Badge variant="danger">{plural(failed.length)}</Badge>
            </div>
            {failed.map((entry) => (
                <CheckBlock key={`${entry.scenarioKey}/${entry.check.key}`} entry={entry} metrics={metrics} />
            ))}
            {!hidePassed && passed.length > 0 && (
                <details className="rounded-md border border-border">
                    <summary className="cursor-pointer p-3 text-sm font-bold">{`WITHIN BOUNDS: ${plural(passed.length)}`}</summary>
                    <div className="flex flex-col gap-3 border-t border-border p-3">
                        {passed.map((entry) => (
                            <CheckBlock key={`${entry.scenarioKey}/${entry.check.key}`} entry={entry} metrics={metrics} />
                        ))}
                    </div>
                </details>
            )}
        </Paper>
    );
}
