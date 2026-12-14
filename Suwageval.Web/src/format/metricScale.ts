import { metricText, type MetricUnit } from "./metrics";
import type { components } from "../api/openapi";

type MetricStat = components["schemas"]["MetricStat"];

const STAT_LABELS: Record<MetricStat, string> = { median: "median", p90: "P90", max: "max" };

export const statLabel = (stat: MetricStat): string => STAT_LABELS[stat];

export function boundLabel(bound: { stat: MetricStat; min: number | null; max: number | null }, unit: MetricUnit): string {
    const stat = statLabel(bound.stat);
    const { min, max } = bound;
    if (min !== null && max !== null) return `${metricText(unit, min)} ≤ ${stat} ≤ ${metricText(unit, max)}`;
    return min !== null ? `${stat} ≥ ${metricText(unit, min)}` : `${stat} ≤ ${metricText(unit, max)}`;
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
