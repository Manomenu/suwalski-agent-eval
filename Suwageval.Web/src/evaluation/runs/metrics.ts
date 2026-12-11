import { metricText, type MetricUnit } from "../../format/metrics";
import type { CheckRunResult, ConversationItem, MetricStat, RunMetric, SampleResult, ScenarioRunResult } from "./api";

export interface MetricCheck {
    scenarioKey: string;
    check: CheckRunResult;
    metric: string;
    stat: MetricStat;
    min: number | null;
    max: number | null;
}

export interface Judgement {
    sample: number;
    passed: boolean;
    unit: MetricUnit;
    stat: MetricStat;
    min: number | null;
    max: number | null;
    values: readonly number[];
    statistic: number | null;
}

const STAT_LABELS: Record<MetricStat, string> = { median: "median", p90: "P90", max: "max" };

export const statLabel = (stat: MetricStat): string => STAT_LABELS[stat];

export function metricChecks(scenarios: readonly ScenarioRunResult[]): MetricCheck[] {
    return scenarios.flatMap((scenario) =>
        scenario.checks.flatMap((check) => {
            const { definition } = check;
            return definition.type === "metric"
                ? [
                      {
                          scenarioKey: scenario.key,
                          check,
                          metric: definition.metric,
                          stat: definition.stat,
                          min: definition.min ?? null,
                          max: definition.max ?? null,
                      },
                  ]
                : [];
        }),
    );
}

export function judgements(check: CheckRunResult): Judgement[] {
    return check.samples.flatMap((sample) =>
        sample.metric == null
            ? []
            : [
                  {
                      sample: sample.sample,
                      passed: sample.passed,
                      unit: sample.metric.unit,
                      stat: sample.metric.stat,
                      min: sample.metric.min ?? null,
                      max: sample.metric.max ?? null,
                      values: sample.metric.values,
                      statistic: sample.metric.statistic ?? null,
                  },
              ],
    );
}

export function boundLabel(bound: { stat: MetricStat; min: number | null; max: number | null }, unit: MetricUnit): string {
    const stat = statLabel(bound.stat);
    const { min, max } = bound;
    if (min !== null && max !== null) return `${metricText(unit, min)} ≤ ${stat} ≤ ${metricText(unit, max)}`;
    return min !== null ? `${stat} ≥ ${metricText(unit, min)}` : `${stat} ≤ ${metricText(unit, max)}`;
}

export function checksOf(metric: string, checks: readonly MetricCheck[]): MetricCheck[] {
    return checks.filter((candidate) => candidate.metric === metric);
}

export interface CheckLine {
    failed: boolean;
    text: string;
}

export function checkLine(unit: MetricUnit, checks: readonly MetricCheck[]): CheckLine | null {
    if (checks.length === 0) return null;
    const failed = checks.filter((candidate) => !candidate.check.passed).length;
    const labels = [...new Set(checks.map((candidate) => boundLabel(candidate, unit)))].join(", ");
    return failed > 0
        ? { failed: true, text: `✗ ${labels} · ${String(failed)} of ${String(checks.length)} checks failed` }
        : { failed: false, text: `✓ ${labels} · ${String(checks.length)} of ${String(checks.length)} checks pass` };
}

export function boundValues(checks: readonly MetricCheck[]): number[] {
    return [...new Set(checks.flatMap((candidate) => [candidate.min, candidate.max]).filter((bound) => bound !== null))];
}

export interface Axis {
    max: number;
    ticks: { value: number; label: string }[];
}

const MAX_INTERVALS = 8;
const STEP_BASES = [1, 2, 5];
const FIRST_EXPONENT = -1;
const LAST_EXPONENT = 8;

function steps(unit: MetricUnit): number[] {
    return Array.from({ length: LAST_EXPONENT - FIRST_EXPONENT + 1 }, (_, index) => FIRST_EXPONENT + index)
        .flatMap((exponent) => STEP_BASES.map((base) => base * 10 ** exponent))
        .filter((step) => unit === "ms" || step >= 1);
}

export function axisFor(unit: MetricUnit, largest: number): Axis {
    const divisor = unit === "ms" ? 1000 : 1;
    const top = largest / divisor;
    const step = steps(unit).find((candidate) => Math.ceil(top / candidate - 1e-9) <= MAX_INTERVALS) ?? 1;
    const intervals = Math.max(1, Math.ceil(top / step - 1e-9));
    const ticks = Array.from({ length: intervals + 1 }, (_, index) => {
        const label = String(Number((index * step).toFixed(1)));
        return { value: index * step * divisor, label: index === intervals && unit === "ms" ? `${label} s` : label };
    });
    return { max: intervals * step * divisor, ticks };
}

export function stackDots(positions: readonly number[], diameter: number): number[] {
    const order = positions.map((position, index) => ({ position, index })).sort((a, b) => a.position - b.position);
    const lastAt: number[] = [];
    const levels = new Array<number>(positions.length).fill(0);
    for (const { position, index } of order) {
        let level = lastAt.findIndex((last) => position - last >= diameter);
        if (level === -1) level = lastAt.length;
        lastAt[level] = position;
        levels[index] = level;
    }
    return levels;
}

export interface Bucket {
    value: number;
    count: number;
}

const MAX_FILLED_BUCKETS = 12;

export function buckets(values: readonly number[]): Bucket[] {
    const largest = Math.max(0, ...values);
    const shown =
        largest <= MAX_FILLED_BUCKETS
            ? Array.from({ length: largest + 1 }, (_, value) => value)
            : [...new Set(values)].sort((a, b) => a - b);
    return shown.map((value) => ({ value, count: values.filter((candidate) => candidate === value).length }));
}

export function bucketsCaption(shown: readonly Bucket[], total: number): string {
    const values = shown.map((bucket) => String(bucket.value));
    const last = values.pop();
    const list = values.length === 0 ? String(last) : `${values.join(", ")} or ${String(last)}`;
    return `samples with ${list} · of ${String(total)}`;
}

export interface Chip {
    text: string;
    over: boolean;
}

export interface SampleChips {
    before: Map<number, Chip[]>;
    end: Chip[];
}

function replyAtOrAfter(output: readonly ConversationItem[], index: number): number | null {
    const found = output.findIndex((item, position) => position >= index && item.kind === "AssistantMessage");
    return found === -1 ? null : found;
}

function chipOf(unit: MetricUnit, name: string, value: number, failed: readonly Judgement[]): Chip {
    const breach = failed.find(
        (judgement) => (judgement.max !== null && value > judgement.max) || (judgement.min !== null && value < judgement.min),
    );
    if (breach === undefined) return { text: `${name} ${metricText(unit, value)}`, over: false };
    const side = breach.max !== null && value > breach.max ? "over" : "under";
    const bound = side === "over" ? breach.max : breach.min;
    const reason =
        breach.statistic === value ? ` · the sample's ${statLabel(breach.stat)}, ${side} the ${metricText(unit, bound)} bound` : "";
    return { text: `${name} ${metricText(unit, value)}${reason}`, over: true };
}

export function sampleChips(scenario: ScenarioRunResult, sample: SampleResult, metrics: readonly RunMetric[]): SampleChips {
    const chips: SampleChips = { before: new Map(), end: [] };
    const output = sample.output ?? [];
    const values = [...(sample.metrics ?? [])].sort((a, b) => a.index - b.index);
    for (const value of values) {
        const unit = metrics.find((metric) => metric.name === value.metric)?.unit;
        if (unit === undefined) continue;
        const failed = metricChecks([scenario])
            .filter((candidate) => candidate.metric === value.metric)
            .flatMap((candidate) => judgements(candidate.check))
            .filter((judgement) => judgement.sample === sample.sample && !judgement.passed);
        const chip = chipOf(unit, value.metric, value.value, failed);
        const slot = unit === "ms" ? replyAtOrAfter(output, value.index) : null;
        if (slot === null) chips.end.push(chip);
        else chips.before.set(slot, [...(chips.before.get(slot) ?? []), chip]);
    }
    return chips;
}

export function checkNote(unit: MetricUnit, checks: readonly MetricCheck[]): string | null {
    if (checks.length === 0) return null;
    const labels = [...new Set(checks.map((candidate) => boundLabel(candidate, unit)))].join(", ");
    const scenarios = new Set(checks.map((candidate) => candidate.scenarioKey)).size;
    const failedIn = [...new Set(checks.filter((candidate) => !candidate.check.passed).map((candidate) => candidate.check.key))];
    const where = `${String(scenarios)} ${scenarios === 1 ? "scenario" : "scenarios"}${failedIn.length === 0 ? "" : `; failed in ${failedIn.join(", ")}`}`;
    return `Check: ${labels} per sample (${where})`;
}

export function metricLabel(metric: Pick<RunMetric, "name" | "source">): string {
    return metric.source === "suwageval" ? "turn time (Suwageval)" : metric.name;
}
