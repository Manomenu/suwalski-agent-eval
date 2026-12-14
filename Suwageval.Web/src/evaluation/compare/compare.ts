import { formatSeconds } from "@maniumek/suwfrontkit";
import { TURN_TIME_METRIC, type MetricUnit } from "../../format/metrics";
import type { ComparedCheck, MetricChange, MetricPoint, RateChange, TimeChange, Trend, VariantCell, VariantCheck, VariantRun } from "./api";

const BASELINE_PARAM = "baseline";

export function baselineOf(baseline: string): string | null {
    const id = baseline.trim();
    return id === "" ? null : id;
}

export function toggledBaseline(current: string | null, clicked: string): string | null {
    return current === clicked ? null : clicked;
}

export function searchWithBaseline(search: string, baseline: string | null): string {
    const parts = search
        .replace(/^\?/, "")
        .split("&")
        .filter((part) => part !== "" && part.split("=")[0] !== BASELINE_PARAM);
    if (baseline !== null) parts.push(`${BASELINE_PARAM}=${encodeURIComponent(baseline)}`);
    return parts.length === 0 ? "" : `?${parts.join("&")}`;
}

type ValueTrend = Trend | null | undefined;

const trendMarker = (value: ValueTrend): string => (value === "Better" ? "▲" : value === "Worse" ? "▼" : "");

export function trendClass(value: ValueTrend): string {
    return value === "Better" ? "text-success" : value === "Worse" ? "text-destructive" : "text-muted-foreground";
}

export function deltaText(value: RateChange): string {
    if (value.trend === "Same") return "±0 pp";
    return `${trendMarker(value.trend)} ${String(Math.abs(value.points))} pp`;
}

export function timeDeltaText(value: TimeChange): string {
    if (value.trend === "Same") return "±0 s";
    return `${value.milliseconds < 0 ? "▼" : "▲"} ${formatSeconds(Math.abs(value.milliseconds))}`;
}

export const TIME_DELTA_HELP =
    "Change of the turn time against the baseline. Lower is better: a green ▼ is faster, a red ▲ is slower. A change under 5 % or 100 ms counts as the same.";

export type Change = "better" | "worse" | "same";

export const BETTER_BACKGROUND = "bg-success-light";
export const WORSE_BACKGROUND = "bg-destructive-light";

export const CHANGE_TEXT: Record<Change, string> = {
    better: "better than the baseline",
    worse: "worse than the baseline",
    same: "same as the baseline",
};

export function changeBackground(change: Change | null | undefined): string {
    return change === "better" ? BETTER_BACKGROUND : change === "worse" ? WORSE_BACKGROUND : "";
}

export function changeOfTrend(trend: ValueTrend): Change | null {
    return trend === "Better" ? "better" : trend === "Worse" ? "worse" : trend === "Same" ? "same" : null;
}

const SHARE_EPSILON = 1e-9;

export function shareChange(share: number | null | undefined, baseline: number | null | undefined): Change | null {
    if (share == null || baseline == null) return null;
    if (Math.abs(share - baseline) < SHARE_EPSILON) return "same";
    return share > baseline ? "better" : "worse";
}

export function scenarioCellChange(cell: VariantCell | null, baseline: VariantCell | null): Change | null {
    const share = (value: VariantCell | null) =>
        value === null || value.checksTotal === 0 ? null : value.checksPassed / value.checksTotal;
    return shareChange(share(cell), share(baseline));
}

export function checkCellChange(
    check: VariantCheck | null,
    baselineCheck: VariantCheck | null,
    compared: ComparedCheck | undefined,
    column: number,
): Change | null {
    if (check === null) return null;
    const trend = changeOfTrend(compared?.cells[column]?.trend);
    return trend ?? shareChange(check.passRate, baselineCheck?.passRate);
}

export function checksChange(
    run: { checksPassed: number; checksFailed: number },
    baseline: { checksPassed: number; checksFailed: number },
): Change | null {
    const share = (value: { checksPassed: number; checksFailed: number }) => {
        const total = value.checksPassed + value.checksFailed;
        return total === 0 ? null : value.checksPassed / total;
    };
    return shareChange(share(run), share(baseline));
}

export function samplesChange(
    run: { samplesDone: number; samplesFailed?: number },
    baseline: { samplesDone: number; samplesFailed?: number },
): Change | null {
    const share = (value: { samplesDone: number; samplesFailed?: number }) =>
        value.samplesDone === 0 ? null : (value.samplesDone - (value.samplesFailed ?? 0)) / value.samplesDone;
    return shareChange(share(run), share(baseline));
}

export function referenceColumn({
    runs,
    baseline,
}: {
    runs: readonly { run: { id: string } }[];
    baseline?: { runId: string } | null;
}): number {
    const index = baseline == null ? -1 : runs.findIndex((column) => column.run.id === baseline.runId);
    return Math.max(index, 0);
}

export function metricNames(runs: readonly Pick<VariantRun, "metrics">[]): string[] {
    const names = runs.flatMap((run) => (run.metrics ?? []).map((metric) => metric.name));
    return [...new Set(names)].filter((name) => name !== TURN_TIME_METRIC);
}

export function metricPoint(run: Pick<VariantRun, "metrics">, name: string): MetricPoint | undefined {
    return run.metrics?.find((candidate) => candidate.name === name);
}

export function metricChangeText(unit: MetricUnit, change: MetricChange): string {
    if (change.trend === "Same") return unit === "ms" ? "±0 s" : "±0";
    const magnitude = Math.abs(change.delta);
    const sign = change.delta < 0 ? "-" : "+";
    return `${sign}${unit === "ms" ? formatSeconds(magnitude) : String(magnitude)}`;
}

export function metricChangeMark(change: MetricChange): string {
    return change.trend === "Same" ? "" : change.delta < 0 ? "▼" : "▲";
}

export const METRIC_MARKS_HELP =
    "In the columns after the baseline each figure shows its change against the baseline: green is better, red is worse, grey is unchanged at the precision shown. ▼ means the value fell, ▲ that it rose.";
