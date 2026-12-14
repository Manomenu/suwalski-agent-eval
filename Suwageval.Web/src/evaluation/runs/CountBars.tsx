import { bucketsCaption, buckets } from "./metrics";

const BAR_AREA = 44;
const MIN_BAR = 3;

export function CountBars({ values, median, p90 }: { values: readonly number[]; median: number; p90: number }) {
    const shown = buckets(values);
    const tallest = Math.max(1, ...shown.map((bucket) => bucket.count));
    return (
        <div className="flex items-end gap-6">
            <div className="flex items-end gap-2">
                {shown.map((bucket) => {
                    const marked = [bucket.value === median ? "median" : null, bucket.value === p90 ? "P90" : null].filter(
                        (mark) => mark !== null,
                    );
                    return (
                        <div key={bucket.value} className="flex w-11 flex-col items-center gap-0.5 text-xs">
                            <span>{bucket.count}</span>
                            <div className="flex items-end" style={{ height: BAR_AREA }}>
                                <div
                                    className="w-9 rounded-t-sm"
                                    style={{
                                        height: Math.max(MIN_BAR, (bucket.count / tallest) * BAR_AREA),
                                        background: marked.length > 0 ? "var(--ctp-mauve)" : "var(--ctp-overlay1)",
                                    }}
                                />
                            </div>
                            <span className="border-t border-border pt-0.5 text-muted-foreground">{bucket.value}</span>
                            <span className="h-4 font-bold" style={{ color: "var(--ctp-mauve)" }}>
                                {marked.join(" · ")}
                            </span>
                        </div>
                    );
                })}
            </div>
            <p className="pb-5 text-xs text-muted-foreground">{bucketsCaption(shown, values.length)}</p>
        </div>
    );
}
