import { metricText, type MetricUnit } from "../../format/metrics";
import { axisFor, type Axis } from "../../format/metricScale";
import { stackDots } from "./metrics";

export const DOT_DIAMETER = 9;
const DOT_COLOR = "var(--ctp-blue)";
const MEDIAN_COLOR = "var(--ctp-mauve)";
export const BOUND_COLOR = "var(--ctp-yellow)";
export const GREY = "var(--ctp-overlay1)";
const AXIS_COLOR = "var(--ctp-surface2)";
const TICK_FONT = 11;

export interface Scale {
    axis: Axis;
    x0: number;
    x1: number;
}

export const xOf = (scale: Scale, value: number): number => scale.x0 + (value / scale.axis.max) * (scale.x1 - scale.x0);

export function scaleOf(unit: MetricUnit, largest: number, x0: number, x1: number): Scale {
    return { axis: axisFor(unit, largest), x0, x1 };
}

export function Dots({ values, scale, baseline }: { values: readonly number[]; scale: Scale; baseline: number }) {
    const xs = values.map((value) => xOf(scale, value));
    const levels = stackDots(xs, DOT_DIAMETER);
    return (
        <>
            {xs.map((x, index) => (
                <circle
                    key={index}
                    cx={x}
                    cy={baseline - (levels[index] ?? 0) * DOT_DIAMETER}
                    r={DOT_DIAMETER / 2 - 0.5}
                    fill={DOT_COLOR}
                />
            ))}
        </>
    );
}

export function stackHeight(values: readonly number[], scale: Scale): number {
    return Math.max(
        0,
        ...stackDots(
            values.map((value) => xOf(scale, value)),
            DOT_DIAMETER,
        ),
    );
}

export function AxisLine({ scale, y }: { scale: Scale; y: number }) {
    return (
        <>
            <line x1={scale.x0} x2={scale.x1} y1={y} y2={y} stroke={AXIS_COLOR} />
            {scale.axis.ticks.map((tick) => (
                <g key={tick.value}>
                    <line x1={xOf(scale, tick.value)} x2={xOf(scale, tick.value)} y1={y} y2={y + 4} stroke={AXIS_COLOR} />
                    <text x={xOf(scale, tick.value)} y={y + 16} fontSize={TICK_FONT} textAnchor="middle" fill="var(--muted-foreground)">
                        {tick.label}
                    </text>
                </g>
            ))}
        </>
    );
}

const WIDTH = 640;
const LEFT = 10;
const RIGHT = 540;
const FIRST_LABEL_Y = 10;
const SECOND_LABEL_Y = 28;
const DOTS_TOP = 46;
const BELOW_DOTS = 24;
const DOTS_ABOVE_AXIS = 22;

export function MetricDots({
    name,
    unit,
    values,
    median,
    p90,
    bounds,
}: {
    name: string;
    unit: MetricUnit;
    values: readonly number[];
    median: number;
    p90: number;
    bounds: readonly number[];
}) {
    const scale = scaleOf(unit, Math.max(...values, ...bounds), LEFT, RIGHT);
    const axisY = DOTS_TOP + stackHeight(values, scale) * DOT_DIAMETER + BELOW_DOTS;
    const baseline = axisY - DOTS_ABOVE_AXIS;
    const ticks = [
        { label: `median ${metricText(unit, median)}`, x: xOf(scale, median), anchor: "end" as const, offset: -4 },
        { label: `P90 ${metricText(unit, p90)}`, x: xOf(scale, p90), anchor: "start" as const, offset: 4 },
    ];
    return (
        <svg viewBox={`0 0 ${String(WIDTH)} ${String(axisY + 24)}`} role="img" aria-label={`Values of ${name}`} className="w-full">
            {bounds.map((bound) => (
                <g key={bound}>
                    <line x1={xOf(scale, bound)} x2={xOf(scale, bound)} y1={0} y2={axisY} stroke={BOUND_COLOR} strokeDasharray="3 3" />
                    <text x={xOf(scale, bound) + 4} y={FIRST_LABEL_Y} fontSize={TICK_FONT} fill={BOUND_COLOR}>
                        {`bound ${metricText(unit, bound)}`}
                    </text>
                </g>
            ))}
            <Dots values={values} scale={scale} baseline={baseline} />
            {ticks.map((tick) => (
                <g key={tick.label}>
                    <text
                        x={tick.x + tick.offset}
                        y={SECOND_LABEL_Y}
                        fontSize={TICK_FONT}
                        fontWeight="bold"
                        textAnchor={tick.anchor}
                        fill={MEDIAN_COLOR}
                    >
                        {tick.label}
                    </text>
                    <line x1={tick.x} x2={tick.x} y1={SECOND_LABEL_Y - 8} y2={SECOND_LABEL_Y + 4} stroke={MEDIAN_COLOR} strokeWidth={2} />
                    <polygon
                        points={`${String(tick.x - 4)},${String(axisY - 12)} ${String(tick.x + 4)},${String(axisY - 12)} ${String(tick.x)},${String(axisY - 5)}`}
                        fill={MEDIAN_COLOR}
                    />
                </g>
            ))}
            <AxisLine scale={scale} y={axisY} />
        </svg>
    );
}
