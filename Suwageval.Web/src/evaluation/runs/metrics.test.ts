import { describe, expect, it } from "vitest";

import type { CheckRunResult, RunMetric, SampleResult, ScenarioRunResult } from "./api";
import { axisFor, boundLabel } from "../../format/metricScale";
import { buckets, bucketsCaption, checkLine, metricChecks, sampleChips, stackDots } from "./metrics";

describe("axisFor", () => {
    it("steps a seconds axis by half seconds up to four seconds and labels the last tick with the unit", () => {
        const axis = axisFor("ms", 3600);
        expect(axis.max).toBe(4000);
        expect(axis.ticks.map((tick) => tick.label)).toEqual(["0", "0.5", "1", "1.5", "2", "2.5", "3", "3.5", "4 s"]);
    });

    it("widens the step when the values are far apart, and never goes below one on a count axis", () => {
        expect(axisFor("ms", 17000).ticks.at(-1)).toEqual({ value: 20000, label: "20 s" });
        expect(axisFor("count", 3).ticks.map((tick) => tick.label)).toEqual(["0", "1", "2", "3"]);
    });

    it("keeps an axis for nothing larger than zero", () => {
        expect(axisFor("ms", 0).ticks).toHaveLength(2);
    });
});

describe("stackDots", () => {
    it("stacks equal and near values and leaves far ones on the first level", () => {
        expect(stackDots([10, 10, 12, 100], 9)).toEqual([0, 1, 2, 0]);
    });

    it("puts a dot beside one that is a diameter away", () => {
        expect(stackDots([0, 9], 9)).toEqual([0, 0]);
    });
});

describe("buckets", () => {
    it("fills the counts from zero to the largest value", () => {
        expect(buckets([0, 0, 2])).toEqual([
            { value: 0, count: 2 },
            { value: 1, count: 0 },
            { value: 2, count: 1 },
        ]);
    });

    it("shows only the values present when they are many", () => {
        expect(buckets([0, 40]).map((bucket) => bucket.value)).toEqual([0, 40]);
    });

    it("says which counts the bars show", () => {
        expect(bucketsCaption(buckets([0, 1, 3]), 12)).toBe("samples with 0, 1, 2 or 3 · of 12");
    });
});

const answerTime: RunMetric = {
    name: "answer-time",
    description: "d",
    better: "lower",
    unit: "ms",
    source: "agent",
    values: [],
    count: 0,
};

function metricCheck(passed: boolean, sample: number, statistic: number, key = "fast"): CheckRunResult {
    return {
        key,
        definition: { type: "metric", key, scenarioKey: "s", metric: "answer-time", stat: "p90", max: 3000 },
        passed,
        samples: [
            {
                sample,
                passed,
                notJudged: false,
                message: "m",
                evidence: [],
                metric: { unit: "ms", stat: "p90", max: 3000, values: [1000, statistic], statistic },
            },
        ],
    } as unknown as CheckRunResult;
}

function sampleOf(output: NonNullable<SampleResult["output"]>, metrics: NonNullable<SampleResult["metrics"]>): SampleResult {
    return { sample: 1, status: "Done", output, metrics };
}

function scenarioOf(checks: CheckRunResult[], samples: SampleResult[]): ScenarioRunResult {
    return { key: "s", checks, samples } as unknown as ScenarioRunResult;
}

describe("checkLine", () => {
    it("says a failed bound with how many checks failed, and a passing one with how many pass", () => {
        const failed = metricChecks([scenarioOf([metricCheck(false, 1, 3500), metricCheck(true, 1, 2500, "other")], [])]);
        expect(checkLine("ms", failed)?.text).toBe("✗ P90 ≤ 3.0 s · 1 of 2 checks failed");
        expect(checkLine("ms", failed.slice(1))).toEqual({ failed: false, text: "✓ P90 ≤ 3.0 s · 1 of 1 checks pass" });
    });

    it("has no line for a metric nothing bounds", () => {
        expect(checkLine("ms", [])).toBeNull();
    });
});

describe("boundLabel", () => {
    it("says both ends of a bound", () => {
        expect(boundLabel({ stat: "median", min: 1000, max: 5000 }, "ms")).toBe("1.0 s ≤ median ≤ 5.0 s");
        expect(boundLabel({ stat: "max", min: 2, max: null }, "count")).toBe("max ≥ 2");
    });
});

describe("sampleChips", () => {
    const output = [
        { kind: "Event", type: "reply.sent", data: {} },
        { kind: "AssistantMessage", text: "one" },
        { kind: "Event", type: "reply.sent", data: {} },
        { kind: "AssistantMessage", text: "two" },
    ] as unknown as NonNullable<SampleResult["output"]>;
    const sample = sampleOf(output, [
        { metric: "answer-time", index: 2, value: 3500 },
        { metric: "answer-time", index: 0, value: 1000 },
        { metric: "corrections", index: 3, value: 2 },
    ]);
    const scenario = scenarioOf([metricCheck(false, 1, 3500)], [sample]);
    const metrics = [answerTime, { ...answerTime, name: "corrections", unit: "count" as const }];

    it("puts a value before the reply at or after its index, red and explained when it is the failing statistic", () => {
        const chips = sampleChips(scenario, sample, metrics);
        expect(chips.before.get(1)).toEqual([{ text: "answer-time 1.0 s", over: false }]);
        expect(chips.before.get(3)).toEqual([{ text: "answer-time 3.5 s · the sample's P90, over the 3.0 s bound", over: true }]);
    });

    it("keeps the count metrics of the sample for the end of the call", () => {
        const chips = sampleChips(scenario, sample, metrics);
        expect(chips.end).toEqual([{ text: "corrections 2", over: false }]);
    });
});
