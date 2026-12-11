import { stringify } from "yaml";

import type { CheckDefinition } from "./api";

const FIRST_KEYS = ["key", "type"];
const LAST_KEYS = ["where", "passThreshold", "samples"];

const LEFT_OUT = ["scenarioKey"];

export function definitionYaml(definition: CheckDefinition): string {
    const where = definition.where != null && Object.keys(definition.where).length > 0 ? definition.where : undefined;
    const entries = Object.entries({ ...definition, where }).filter(([name, value]) => value !== undefined && !LEFT_OUT.includes(name));
    const take = (names: string[]) => names.flatMap((name) => entries.filter(([entryName]) => entryName === name));
    const middle = entries.filter(([name]) => !FIRST_KEYS.includes(name) && !LAST_KEYS.includes(name));

    return stringify(Object.fromEntries([...take(FIRST_KEYS), ...middle, ...take(LAST_KEYS)]), { lineWidth: 0 });
}

function subject(definition: CheckDefinition): string {
    switch (definition.type) {
        case "tool-called":
        case "tool-not-called":
            return [definition.type, definition.tool, definition.by == null ? null : `by ${definition.by}`]
                .filter((part) => part !== null)
                .join(" ");
        case "event": {
            const parts = [
                definition.last === true ? "last" : null,
                definition.exactly == null ? null : `exactly ${String(definition.exactly)}`,
                definition.min == null ? null : `at least ${String(definition.min)}`,
                definition.max == null ? null : `at most ${String(definition.max)}`,
            ];
            return ["event", definition.event, ...parts.filter((part) => part != null)].join(" ");
        }
        case "event-not-emitted":
            return `${definition.type} ${definition.event}`;
        case "cited":
            return `cited ${definition.sources.join(", ")}`;
        case "text": {
            const parts = [
                definition.contains == null ? null : `contains ${quotedTexts(definition.contains)}`,
                definition.notContains == null ? null : `not contains ${quotedTexts(definition.notContains)}`,
                definition.pattern == null ? null : `pattern ${JSON.stringify(definition.pattern)}`,
            ];
            return ["text", ...parts.filter((part) => part !== null)].join(" ");
        }
        case "message-count": {
            const parts = [
                definition.role,
                definition.exactly == null ? null : `exactly ${String(definition.exactly)}`,
                definition.min == null ? null : `at least ${String(definition.min)}`,
                definition.max == null ? null : `at most ${String(definition.max)}`,
            ];
            return ["message-count", ...parts.filter((part) => part != null)].join(" ");
        }
        case "metric": {
            const parts = [
                definition.min == null ? null : `at least ${String(definition.min)}`,
                definition.max == null ? null : `at most ${String(definition.max)}`,
            ];
            return ["metric", definition.metric, definition.stat, ...parts.filter((part) => part != null)].join(" ");
        }
        case "judge":
            return "judge";
    }
}

function quotedTexts(texts: string | readonly string[]): string {
    return (typeof texts === "string" ? [texts] : texts).map((text) => JSON.stringify(text)).join(", ");
}

function turnPart(turn: unknown): string | null {
    if (typeof turn === "number" || turn === "last") return `turn ${String(turn)}`;
    return null;
}

function duringPart(during: NonNullable<NonNullable<CheckDefinition["where"]>["during"]>): string {
    return during.data == null ? `during ${during.event}` : `during ${during.event} ${JSON.stringify(during.data)}`;
}

export function definitionSummary(definition: CheckDefinition): string {
    const where = definition.where;
    const threshold = definition.passThreshold;
    const parts = [
        subject(definition),
        turnPart(where?.turn),
        where?.after == null ? null : `after ${where.after}`,
        where?.before == null ? null : `before ${where.before}`,
        where?.during == null ? null : duringPart(where.during),
        threshold === undefined ? null : `threshold ${String(Math.round(threshold * 100))}%`,
        definition.samples == null ? null : `${String(definition.samples)} ${definition.samples === 1 ? "sample" : "samples"}`,
    ];
    return parts.filter((part) => part !== null).join(" · ");
}

export function revisionNote(revision: number, latest: number): string | null {
    return latest > revision ? `Changed since this run (rev ${String(revision)} → ${String(latest)})` : null;
}
