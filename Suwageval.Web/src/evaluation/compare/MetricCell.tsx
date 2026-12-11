import { metricText } from "../../format/metrics";
import type { MetricChange, MetricPoint } from "./api";
import { metricChangeMark, metricChangeText, trendClass } from "./compare";

function Figure({
    label,
    unit,
    value,
    change,
}: {
    label: string;
    unit: MetricPoint["unit"];
    value: number | null | undefined;
    change: MetricChange | null | undefined;
}) {
    return (
        <div className="flex flex-wrap items-baseline gap-x-2">
            <span className="text-xs text-muted-foreground">{label}</span>
            <span>{metricText(unit, value)}</span>
            {change != null && (
                <span className={`text-xs ${trendClass(change.trend)}`} data-change={change.trend.toLowerCase()}>
                    {metricChangeMark(change)} {metricChangeText(unit, change)}
                </span>
            )}
        </div>
    );
}

export function MetricCell({ point }: { point: MetricPoint | undefined }) {
    if (point === undefined) return <span>—</span>;
    if (point.median == null) return <span>n {point.count}</span>;
    return (
        <div className="flex flex-col gap-0.5">
            <Figure label="median" unit={point.unit} value={point.median} change={point.medianChange} />
            <Figure label="P90" unit={point.unit} value={point.p90} change={point.p90Change} />
            <span className="text-xs text-muted-foreground">n {point.count}</span>
        </div>
    );
}
