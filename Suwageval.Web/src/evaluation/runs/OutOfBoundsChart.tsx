import { metricText, type MetricUnit } from "../../format/metrics";
import { AxisLine, BOUND_COLOR, DOT_DIAMETER, Dots, GREY, scaleOf, stackHeight, xOf } from "./MetricDots";
import { statLabel } from "../../format/metricScale";
import { type Judgement } from "./metrics";

const WIDTH = 880;
const LABEL_COLUMN = 180;
const X0 = LABEL_COLUMN + 10;
const X1 = 760;
const HEADER = 34;
const ROW_BASE = 46;
const FONT = 11;
const OVER = "var(--ctp-red)";
const WITHIN = "var(--ctp-green)";

export function OutOfBoundsChart({
    unit,
    rows,
    runMedian,
    runP90,
}: {
    unit: MetricUnit;
    rows: readonly Judgement[];
    runMedian: number | null;
    runP90: number | null;
}) {
    const first = rows[0];
    const lines = [first?.min ?? null, first?.max ?? null].filter((bound) => bound !== null);
    const largest = Math.max(0, ...rows.flatMap((row) => [...row.values, row.statistic ?? 0]), ...lines, runMedian ?? 0, runP90 ?? 0);
    const scale = scaleOf(unit, largest, X0, X1);
    const layout = rows.reduce<{ judgement: Judgement; top: number; height: number }[]>((placed, judgement) => {
        const previous = placed.at(-1);
        const top = previous === undefined ? HEADER : previous.top + previous.height;
        return [...placed, { judgement, top, height: ROW_BASE + stackHeight(judgement.values, scale) * DOT_DIAMETER }];
    }, []);
    const bottom = layout.length === 0 ? HEADER : (layout.at(-1)?.top ?? 0) + (layout.at(-1)?.height ?? 0);
    const refs = [
        { label: `run median ${metricText(unit, runMedian)}`, value: runMedian, anchor: "end" as const, offset: -4 },
        { label: `run P90 ${metricText(unit, runP90)}`, value: runP90, anchor: "start" as const, offset: 4 },
    ];

    return (
        <svg viewBox={`0 0 ${String(WIDTH)} ${String(bottom + 28)}`} role="img" aria-label="Samples against the bound" className="w-full">
            {refs.map((ref) =>
                ref.value === null ? null : (
                    <g key={ref.label}>
                        <line x1={xOf(scale, ref.value)} x2={xOf(scale, ref.value)} y1={18} y2={bottom} stroke={GREY} />
                        <text x={xOf(scale, ref.value) + ref.offset} y={14} fontSize={FONT} textAnchor={ref.anchor} fill={GREY}>
                            {ref.label}
                        </text>
                    </g>
                ),
            )}
            {lines.map((bound) => (
                <g key={bound}>
                    <line
                        x1={xOf(scale, bound)}
                        x2={xOf(scale, bound)}
                        y1={18}
                        y2={bottom}
                        stroke={BOUND_COLOR}
                        strokeDasharray="3 3"
                        strokeWidth={2}
                    />
                    <text x={xOf(scale, bound) + 4} y={14} fontSize={FONT} fontWeight="bold" fill={BOUND_COLOR}>
                        {`bound ${metricText(unit, bound)}`}
                    </text>
                </g>
            ))}
            {layout.map(({ judgement, top, height }) => {
                const baseline = top + height - 12;
                const color = judgement.passed ? WITHIN : OVER;
                const statistic = judgement.statistic;
                return (
                    <g key={judgement.sample}>
                        <text x={0} y={baseline + 4} fontSize={12} fill="currentColor">
                            {`sample ${String(judgement.sample)} · ${String(judgement.values.length)} ${judgement.values.length === 1 ? "value" : "values"}`}
                        </text>
                        <line x1={X0} x2={X1} y1={baseline} y2={baseline} stroke="var(--ctp-surface1)" />
                        <Dots values={judgement.values} scale={scale} baseline={baseline} />
                        {statistic !== null && (
                            <>
                                <text
                                    x={xOf(scale, statistic)}
                                    y={top + 12}
                                    fontSize={FONT}
                                    fontWeight="bold"
                                    textAnchor="middle"
                                    fill={color}
                                >
                                    {`${statLabel(judgement.stat)} ${metricText(unit, statistic)} ${judgement.passed ? "✓" : "✗"}`}
                                </text>
                                <line
                                    x1={xOf(scale, statistic)}
                                    x2={xOf(scale, statistic)}
                                    y1={top + 17}
                                    y2={top + 25}
                                    stroke={color}
                                    strokeWidth={3}
                                />
                            </>
                        )}
                    </g>
                );
            })}
            <AxisLine scale={scale} y={bottom + 4} />
        </svg>
    );
}
