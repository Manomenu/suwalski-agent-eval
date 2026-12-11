import { formatSeconds } from "@maniumek/suwfrontkit";

import type { components } from "../api/openapi";

export type MetricUnit = components["schemas"]["MetricUnit"];

export type MetricBetter = components["schemas"]["MetricBetter"];

export const metricDirectionText = (better: MetricBetter): string => (better === "lower" ? "Lower is better" : "Higher is better");

export const TURN_TIME_METRIC = "turn-time";

export function metricText(unit: MetricUnit, value: number | null | undefined): string {
    if (value == null) return "—";
    return unit === "ms" ? formatSeconds(value) : String(value);
}
