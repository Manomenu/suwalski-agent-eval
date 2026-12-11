import { expect, test } from "@playwright/test";

import { runToEnd } from "../../../e2e/agentSteps";
import { seedVoiceRun } from "../../../e2e/voiceAgent";

test("AC-agent-metrics-4: the comparison shows each metric's median and P90 in every run's column", async ({ page, request }) => {
    const { agent, runId, server } = await seedVoiceRun(request, "e2e-metric-compare");
    try {
        const second = await runToEnd(request, { agent });

        await page.goto(`/compare?runs=${runId},${second}`);

        const row = page.getByRole("row", { name: /^answer-time/ });
        await expect(row.getByRole("cell")).toHaveText(["answer-time", "median 2.2 s · P90 3.5 s · n 8", "median 2.2 s · P90 3.5 s · n 8"]);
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
