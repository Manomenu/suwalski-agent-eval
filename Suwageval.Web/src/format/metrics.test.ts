import { describe, expect, it } from "vitest";

import { metricText } from "./metrics";

describe("metricText", () => {
    it("shows milliseconds as seconds and a count as a whole number", () => {
        expect(metricText("ms", 2150)).toBe("2.2 s");
        expect(metricText("count", 3)).toBe("3");
    });

    it("shows a missing value as a dash", () => {
        expect(metricText("ms", null)).toBe("—");
        expect(metricText("count", undefined)).toBe("—");
    });
});
