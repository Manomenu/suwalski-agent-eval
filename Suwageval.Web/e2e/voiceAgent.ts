import type { APIRequestContext } from "@playwright/test";

import { createAgent, runToEnd, serveAgent, type RunningAgent } from "./agentSteps";

const event = (type: string, data: object) => ({ kind: "Event", type, data });
const reply = (text: string) => ({ kind: "AssistantMessage", text });

const call = (latencies: number[], corrections: number) => [
    ...latencies.flatMap((latencyMs, index) => [event("reply.sent", { latencyMs }), reply(`Answer ${String(index + 1)}.`)]),
    event("call.ended", { corrections }),
];

const SLOW_CALL = call([1900, 2200, 2400, 3500], 2);
const FAST_CALL = call([1800, 2000, 2100, 2500], 0);

const QUICK_CALL = call([1000, 1100, 1200, 1400], 3);
const QUICKER_CALL = call([900, 1000, 1100, 1300], 4);

const BOUND_MS = 3000;

const CONTEXT = {
    events: [
        { type: "reply.sent", dataSchema: { type: "object", properties: { latencyMs: { type: "integer" } } } },
        { type: "call.ended", dataSchema: { type: "object", properties: { corrections: { type: "integer" } } } },
    ],
};

const METRICS = [
    {
        name: "answer-time",
        description: "From the end of the caller's speech to the bot's first sound.",
        event: "reply.sent",
        value: "latencyMs",
        unit: "ms",
        better: "lower",
    },
    {
        name: "corrections",
        description: "How many times the bot corrected itself in a call.",
        event: "call.ended",
        value: "corrections",
        unit: "count",
        better: "lower",
    },
    {
        name: "surge-warnings",
        description: "How many surge warnings the bot gave.",
        event: "call.ended",
        data: { corrections: -1 },
        value: "corrections",
        unit: "count",
        better: "lower",
    },
];

const CHECKS = [
    { type: "metric", key: "answers-fast", scenarioKey: "greets", metric: "answer-time", stat: "p90", max: BOUND_MS },
    { type: "metric", key: "median-fast", scenarioKey: "greets", metric: "answer-time", stat: "median", max: 5000 },
];

const SCENARIO = { key: "greets", samples: 2, conversation: [{ kind: "UserMessage", text: "Hello" }] };

export interface VoiceRun {
    agent: string;
    runId: string;
    server: RunningAgent;
}

export async function seedVoiceRun(request: APIRequestContext, label: string): Promise<VoiceRun> {
    const server = await serveAgent({ label, context: CONTEXT, answers: [SLOW_CALL, FAST_CALL, QUICK_CALL, QUICKER_CALL] });
    const agent = `${label}-${String(Date.now())}`;
    await createAgent(request, { name: agent, endpointUrl: server.endpointUrl, scenarios: [SCENARIO], checks: CHECKS, metrics: METRICS });
    return { agent, server, runId: await runToEnd(request, { agent }) };
}
