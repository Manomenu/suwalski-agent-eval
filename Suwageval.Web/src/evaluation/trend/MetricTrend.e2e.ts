import { expect, test } from "@playwright/test";

import { runToEnd } from "../../../e2e/agentSteps";
import { seedVoiceRun } from "../../../e2e/voiceAgent";

test("AC-agent-metrics-4: the agent's trend draws each metric's median and P90 per run beside the turn time", async ({ page, request }) => {
    const { agent, server } = await seedVoiceRun(request, "e2e-metric-trend");
    try {
        await page.goto(`/agents/${agent}/evaluation`);
        const answer = page.getByRole("region", { name: "answer-time", exact: true });
        await expect(answer.getByText("The trend appears after two finished runs that measured it.", { exact: true })).toBeVisible();

        await runToEnd(request, { agent });
        await page.reload();

        await expect(answer.locator(".recharts-line")).toHaveCount(2);
        await expect(answer.getByRole("list", { name: "Series" }).getByRole("listitem")).toHaveText(["Median", "P90"]);
        await expect(page.getByRole("region", { name: "corrections", exact: true }).locator(".recharts-line")).toHaveCount(2);
        await expect(page.getByRole("region", { name: "Turn time", exact: true })).toBeVisible();
        await expect(page.getByRole("region", { name: "turn-time", exact: true })).toHaveCount(0);
    } finally {
        server.close();
    }
});
