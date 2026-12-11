import { Paper } from "@maniumek/suwfrontkit";

import { type RunPassRates } from "./api";
import { TrendChart } from "./TrendChart";
import { ALL_SERIES, METRIC_SERIES, metricRows, metricUnit, TREND_MIN_RUNS, withMetric } from "./trend";

export function MetricTrend({ points, name }: { points: RunPassRates[]; name: string }) {
    const measured = withMetric(points, name);
    const unit = metricUnit(points, name);
    return (
        <Paper role="region" aria-label={name} className="flex flex-col gap-3">
            <h3 className="text-[22px] font-bold">{name}</h3>
            {measured.length < TREND_MIN_RUNS ? (
                <p className="text-muted-foreground">The trend appears after two finished runs that measured it.</p>
            ) : (
                <TrendChart
                    points={measured}
                    rows={metricRows(measured, name)}
                    names={[ALL_SERIES, ...METRIC_SERIES]}
                    shown={[...METRIC_SERIES]}
                    format={(value) => (unit === "ms" ? `${value.toFixed(1)} s` : String(value))}
                    domain={[0, "auto"]}
                    wholeNumbers={unit === "count"}
                />
            )}
        </Paper>
    );
}
