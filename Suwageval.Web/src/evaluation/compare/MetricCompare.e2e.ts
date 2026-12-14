import { expect, test } from "@playwright/test";

import { runToEnd } from "../../../e2e/agentSteps";
import { seedVoiceRun } from "../../../e2e/voiceAgent";

test("AC-agent-metrics-4: the comparison marks each metric's median and P90 better, worse or unchanged against the baseline", async ({
    page,
    request,
}) => {
    const { agent, runId, server } = await seedVoiceRun(request, "e2e-metric-compare");
    try {
        const second = await runToEnd(request, { agent });

        await page.goto(`/compare?runs=${runId},${second}&baseline=${runId}`);

        const answer = page.getByRole("row", { name: /^answer-time/ });
        const baseline = answer.getByRole("cell").nth(1);
        await expect(baseline).toContainText("2.2 s");
        await expect(baseline).not.toContainText("▼");
        const faster = answer.getByRole("cell").nth(2);
        await expect(faster.locator("[data-change=better]")).toHaveText(["▼ -1.1 s", "▼ -2.1 s"]);

        const corrections = page
            .getByRole("row", { name: /^corrections/ })
            .getByRole("cell")
            .nth(2);
        await expect(corrections.locator("[data-change=worse]")).toHaveText(["▲ +2.5", "▲ +2"]);
        await expect(
            page
                .getByRole("row", { name: /^surge-warnings/ })
                .getByRole("cell")
                .nth(1),
        ).toHaveText("n 0");
        await expect(page.getByRole("row", { name: /^turn-time/ })).toHaveCount(0);
    } finally {
        server.close();
    }
});

test("AC-agent-metrics-4: a metric explains its direction and how to read the marks", async ({ page, request }) => {
    const { agent, runId, server } = await seedVoiceRun(request, "e2e-metric-compare-info");
    try {
        const second = await runToEnd(request, { agent });

        await page.goto(`/compare?runs=${runId},${second}&baseline=${runId}`);
        await page.getByRole("button", { name: "About answer-time", exact: true }).click();

        const popover = page.getByRole("dialog", { name: "answer-time", exact: true });
        await expect(popover.getByText("From the end of the caller's speech to the bot's first sound.", { exact: true })).toBeVisible();
        await expect(popover.getByText("Lower is better", { exact: true })).toBeVisible();
        await expect(popover.getByText("green is better, red is worse", { exact: false })).toBeVisible();
    } finally {
        server.close();
    }
});
