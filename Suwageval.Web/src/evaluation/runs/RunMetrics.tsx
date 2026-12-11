import { Paper } from "@maniumek/suwfrontkit";

import { InfoPopover } from "../../help/InfoPopover";
import { metricText } from "../../format/metrics";
import type { RunMetric } from "./api";
import { CountBars } from "./CountBars";
import { MetricDots } from "./MetricDots";
import { boundValues, checkLine, checkNote, checksOf, metricLabel, type MetricCheck } from "./metrics";

const AGENT_DEFINED = "Defined in agent.yaml.";
const TURN_TIME_DEFINED = "Suwageval's own measure: from sending the caller's line to the agent's whole answer.";
const READ_DOTS = "Each dot is one value in the run; purple ticks are the run's median and P90; dashed line is a check's bound.";
const READ_BARS = "Each bar counts the values of the run that were this number; purple bars are the run's median and P90.";

function MetricInfo({ metric, checks }: { metric: RunMetric; checks: readonly MetricCheck[] }) {
    const note = checkNote(metric.unit, checks);
    return (
        <InfoPopover about={metricLabel(metric)}>
            <p>{metric.description}</p>
            <p className="text-xs text-muted-foreground">{metric.source === "agent" ? AGENT_DEFINED : TURN_TIME_DEFINED}</p>
            {note !== null && <p>{note}</p>}
            <p className="text-xs text-muted-foreground">{metric.unit === "ms" ? READ_DOTS : READ_BARS}</p>
        </InfoPopover>
    );
}

function Figure({ label, value }: { label: string; value: string }) {
    return (
        <div className="flex flex-col">
            <span className="text-xs text-muted-foreground">{label}</span>
            <span className="text-2xl leading-tight font-bold">{value}</span>
        </div>
    );
}

function MetricRow({ metric, checks }: { metric: RunMetric; checks: readonly MetricCheck[] }) {
    const { median, p90 } = metric;
    const line = checkLine(metric.unit, checks);
    const measured = median != null && p90 != null;
    return (
        <div
            role="group"
            aria-label={metricLabel(metric)}
            className="grid gap-4 border-t border-border py-3 first:border-t-0 md:grid-cols-[300px_1fr]"
        >
            <div className="flex flex-col gap-1.5">
                <div className="flex items-center gap-2">
                    <h4 className="font-mono text-base font-bold">{metricLabel(metric)}</h4>
                    <MetricInfo metric={metric} checks={checks} />
                </div>
                <div className="flex items-end gap-5">
                    {measured && <Figure label="median" value={metricText(metric.unit, median)} />}
                    {measured && <Figure label="P90" value={metricText(metric.unit, p90)} />}
                    <span className="pb-1 text-xs text-muted-foreground">{`n ${String(metric.count)}`}</span>
                </div>
                <p
                    className={line?.failed === true ? "text-xs" : "text-xs text-muted-foreground"}
                    style={line?.failed === true ? { color: "var(--ctp-red)" } : undefined}
                >
                    {line === null ? "no bound" : line.text}
                </p>
            </div>
            {measured && (
                <div className="flex items-center">
                    {metric.unit === "ms" ? (
                        <MetricDots
                            name={metric.name}
                            unit={metric.unit}
                            values={metric.values}
                            median={median}
                            p90={p90}
                            bounds={boundValues(checks)}
                        />
                    ) : (
                        <CountBars values={metric.values} median={median} p90={p90} />
                    )}
                </div>
            )}
        </div>
    );
}

export function RunMetrics({ metrics, checks }: { metrics: readonly RunMetric[]; checks: readonly MetricCheck[] }) {
    if (metrics.length === 0) return null;
    return (
        <Paper role="region" aria-label="Run metrics" className="flex flex-col gap-1">
            <h3 className="text-[22px] font-bold">Run metrics</h3>
            {metrics.map((metric) => (
                <MetricRow key={metric.name} metric={metric} checks={checksOf(metric.name, checks)} />
            ))}
        </Paper>
    );
}
