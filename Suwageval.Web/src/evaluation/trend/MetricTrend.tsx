import { Paper } from "@maniumek/suwfrontkit";

import { InfoPopover } from "../../help/InfoPopover";
import { metricDirectionText } from "../../format/metrics";
import { type RunPassRates } from "./api";
import { TrendChart } from "./TrendChart";
import {
    ALL_SERIES,
    METRIC_SERIES,
    metricAxis,
    metricBounds,
    metricPointOf,
    metricRows,
    metricUnit,
    TREND_MIN_RUNS,
    withMetric,
} from "./trend";

const P90_SERIES = "P90";
const READ_TREND =
    "Each point is one run: the solid line is the median, the dashed line the P90. Dashed red lines are the bounds of the agent's metric checks.";

export function MetricTrend({ points, name }: { points: RunPassRates[]; name: string }) {
    const measured = withMetric(points, name);
    const unit = metricUnit(points, name);
    const metric = metricPointOf(points, name);
    const axis = metricAxis(measured, name);
    return (
        <Paper role="region" aria-label={name} className="flex flex-col gap-3">
            <div className="flex flex-col gap-0.5">
                <div className="flex items-center gap-2">
                    <h3 className="text-[22px] font-bold">{name}</h3>
                    {metric !== undefined && (
                        <InfoPopover about={name}>
                            <p>{metric.description}</p>
                            <p>{metricDirectionText(metric.better)}</p>
                            <p className="text-xs text-muted-foreground">{READ_TREND}</p>
                        </InfoPopover>
                    )}
                </div>
                {metric !== undefined && (
                    <p className="text-sm text-muted-foreground">{metricDirectionText(metric.better).toLowerCase()}</p>
                )}
            </div>
            {measured.length < TREND_MIN_RUNS ? (
                <p className="text-muted-foreground">The trend appears after two finished runs that measured it.</p>
            ) : (
                <TrendChart
                    points={measured}
                    rows={metricRows(measured, name)}
                    names={[ALL_SERIES, ...METRIC_SERIES]}
                    shown={[...METRIC_SERIES]}
                    dashed={[P90_SERIES]}
                    format={(value) => (unit === "ms" ? `${value.toFixed(1)} s` : String(value))}
                    domain={[0, axis.max]}
                    ticks={axis.ticks}
                    bounds={metricBounds(measured, name)}
                    wholeNumbers={unit === "count"}
                />
            )}
        </Paper>
    );
}
