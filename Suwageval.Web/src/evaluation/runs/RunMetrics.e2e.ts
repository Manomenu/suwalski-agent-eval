import { expect, test } from "@playwright/test";

import { seedVoiceRun } from "../../../e2e/voiceAgent";

test("AC-agent-metrics-2: the run shows each metric with its median, P90, count and spread, the agent's first and the turn time last", async ({
    page,
    request,
}) => {
    const { runId, server } = await seedVoiceRun(request, "e2e-metrics-run");
    try {
        await page.goto(`/runs/${runId}`);

        const panel = page.getByRole("region", { name: "Run metrics", exact: true });
        await expect(panel.getByRole("group")).toHaveText([/answer-time/, /corrections/, /surge-warnings/, /turn time \(Suwageval\)/]);
        const answer = panel.getByRole("group", { name: "answer-time", exact: true });
        await expect(answer.getByText("n 8", { exact: true })).toBeVisible();
        await expect(answer.getByText("2.2 s", { exact: true })).toBeVisible();
        await expect(answer.getByText("3.5 s", { exact: true }).first()).toBeVisible();
        await expect(answer.getByRole("img", { name: "Values of answer-time", exact: true }).locator("circle")).toHaveCount(8);
        await expect(answer.getByText("bound 3.0 s", { exact: true })).toBeVisible();
        await expect(answer.getByText("✗ P90 ≤ 3.0 s, median ≤ 5.0 s · 1 of 2 checks failed", { exact: true })).toBeVisible();

        const corrections = panel.getByRole("group", { name: "corrections", exact: true });
        await expect(corrections.getByText("no bound", { exact: true })).toBeVisible();
        await expect(corrections.getByText("samples with 0, 1 or 2 · of 2", { exact: true })).toBeVisible();
        await expect(corrections.getByRole("img")).toHaveCount(0);
    } finally {
        server.close();
    }
});

test("AC-agent-metrics-2: a metric with no value shows a count of 0 and no median or chart", async ({ page, request }) => {
    const { runId, server } = await seedVoiceRun(request, "e2e-metrics-none");
    try {
        await page.goto(`/runs/${runId}`);

        const row = page
            .getByRole("region", { name: "Run metrics", exact: true })
            .getByRole("group", { name: "surge-warnings", exact: true });
        await expect(row.getByText("n 0", { exact: true })).toBeVisible();
        await expect(row.getByText("median", { exact: true })).toHaveCount(0);
        await expect(row.getByText("samples with", { exact: false })).toHaveCount(0);
    } finally {
        server.close();
    }
});

test("AC-agent-metrics-9: the information of a metric and of the out-of-bounds panel opens above its icon", async ({ page, request }) => {
    const { runId, server } = await seedVoiceRun(request, "e2e-metrics-info");
    try {
        await page.goto(`/runs/${runId}`);

        const icon = page.getByRole("button", { name: "About answer-time", exact: true });
        await icon.click();
        const popover = page.getByRole("dialog", { name: "answer-time", exact: true });
        await expect(popover.getByText("From the end of the caller's speech to the bot's first sound.", { exact: true })).toBeVisible();
        await expect(popover.getByText("Defined in agent.yaml.", { exact: true })).toBeVisible();
        await expect(popover.getByText("Check: P90 ≤ 3.0 s, median ≤ 5.0 s per sample", { exact: false })).toBeVisible();
        await expect(popover.getByText("Each dot is one value in the run", { exact: false })).toBeVisible();
        const [iconBox, popoverBox] = [await icon.boundingBox(), await popover.boundingBox()];
        expect((popoverBox?.y ?? 0) + (popoverBox?.height ?? 0)).toBeLessThanOrEqual(iconBox?.y ?? 0);

        await page.keyboard.press("Escape");
        await expect(popover).toHaveCount(0);

        await page.getByRole("button", { name: "About turn time (Suwageval)", exact: true }).click();
        await expect(page.getByText("Suwageval's own measure: from sending the caller's line to the agent's whole answer.")).toBeVisible();

        await page.getByRole("button", { name: "About Out of bounds", exact: true }).click();
        const bounds = page.getByRole("dialog", { name: "Out of bounds", exact: true });
        await expect(bounds.getByText("A check judges each sample on its own", { exact: false })).toBeVisible();
        await expect(bounds.getByText("The tick above a row is that sample's statistic", { exact: false })).toBeVisible();
    } finally {
        server.close();
    }
});

test("AC-agent-metrics-10: a failed metric check shows each sample against its bound without a click, and passed ones wait", async ({
    page,
    request,
}) => {
    const { runId, server } = await seedVoiceRun(request, "e2e-metrics-bounds");
    try {
        await page.goto(`/runs/${runId}`);

        const panel = page.getByRole("region", { name: "Out of bounds", exact: true });
        await expect(panel.getByText("FAILED", { exact: true })).toBeVisible();
        await expect(panel.getByRole("heading", { name: "greets", exact: true }).first()).toBeVisible();
        await expect(panel.getByText("answer-time P90 ≤ 3.0 s", { exact: true })).toBeVisible();
        await expect(panel.getByText("1 of 2 samples within the bound, all required", { exact: true })).toBeVisible();
        await expect(panel.getByText("sample 1 · 4 values", { exact: true }).first()).toBeVisible();
        await expect(panel.getByText("P90 3.5 s ✗", { exact: true })).toBeVisible();
        await expect(panel.getByText("P90 2.5 s ✓", { exact: true })).toBeVisible();
        await expect(panel.getByText("run median 2.2 s", { exact: true }).first()).toBeVisible();
        await expect(panel.getByText("run P90 3.5 s", { exact: true }).first()).toBeVisible();
        await expect(panel.getByText("bound 3.0 s", { exact: true }).first()).toBeVisible();
        await expect(panel.getByText("median-fast", { exact: true })).toBeHidden();

        await panel.getByText("WITHIN BOUNDS: 1 METRIC CHECK", { exact: true }).click();
        await expect(panel.getByText("median-fast", { exact: true })).toBeVisible();

        await page.getByRole("button", { name: "Hide passed checks", exact: true }).click();
        await expect(panel.getByText("FAILED", { exact: true })).toBeVisible();
        await expect(panel.getByText("WITHIN BOUNDS: 1 METRIC CHECK", { exact: true })).toHaveCount(0);
    } finally {
        server.close();
    }
});

test("AC-agent-metrics-8: an open conversation shows each value before its reply, the failing one red and explained, and the counts at the end", async ({
    page,
    request,
}) => {
    const { runId, server } = await seedVoiceRun(request, "e2e-metrics-chips");
    try {
        await page.goto(`/runs/${runId}`);

        for (const summary of await page.locator("summary", { hasText: "Agent output, sample" }).all()) await summary.click();
        await expect(page.getByText("answer-time 1.9 s", { exact: true })).toBeVisible();
        const failing = page.getByText("answer-time 3.5 s · the sample's P90, over the 3.0 s bound", { exact: true });
        await expect(failing).toBeVisible();
        await expect(page.getByText("End of call", { exact: true }).first()).toBeVisible();
        await expect(page.getByText("corrections 2", { exact: true })).toBeVisible();
        await expect(failing.locator("xpath=ancestor::div[contains(@class,'gap-1.5')][1]/following-sibling::*[1]")).toContainText(
            "Answer 4.",
        );
    } finally {
        server.close();
    }
});
