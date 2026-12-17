import { expect, test } from "vitest";

import type { Blocks } from "./blocks/block.ts";
import { page } from "./blocks/page.ts";
import { Mistake, parse } from "./parse.ts";

const run = (): Promise<void> => Promise.resolve();
const BLOCKS: Blocks = {
    open: { args: ["path"], does: "", run },
    fill: { args: ["label", "text"], does: "", run },
    reload: { args: [], does: "", run },
};
const URL = "http://127.0.0.1:3230";

test("blocks come out in the order given, each with its own arguments", () => {
    const plan = parse(["add-note", "--open", "/notes", "--fill", "New note", "buy milk", "--reload"], BLOCKS, URL);

    expect(plan).toEqual({
        name: "add-note",
        url: URL,
        steps: [
            { block: "open", args: ["/notes"] },
            { block: "fill", args: ["New note", "buy milk"] },
            { block: "reload", args: [] },
        ],
    });
});

test("--url replaces the address and is not a block", () => {
    const plan = parse(["demo", "--url", "http://127.0.0.1:3399", "--reload"], BLOCKS, URL);

    expect(plan.url).toBe("http://127.0.0.1:3399");
    expect(plan.steps).toEqual([{ block: "reload", args: [] }]);
});

test.each([
    [["--open", "/notes"], "names the recording"],
    [["demo"], "at least one block"],
    [["demo", "--dance"], "no block --dance"],
    [["demo", "--fill", "New note"], "--fill <label> <text> takes 2 argument(s), got 1"],
    [["demo", "/notes"], "belongs to no block"],
    [["demo", "--url", "--reload"], "--url takes one address"],
])("%j is refused with a sentence that says the fix", (argv, sentence) => {
    expect(() => parse(argv, BLOCKS, URL)).toThrow(Mistake);
    expect(() => parse(argv, BLOCKS, URL)).toThrow(sentence);
});

test("a text that starts with -- but names no block is an argument", () => {
    const plan = parse(["demo", "--fill", "Title", "--- end ---", "--reload"], BLOCKS, URL);

    expect(plan.steps).toEqual([
        { block: "fill", args: ["Title", "--- end ---"] },
        { block: "reload", args: [] },
    ]);
});

test.each([
    [["demo", "--pause", "soon"], "--pause <seconds>: the seconds are a positive number"],
    [["demo", "--pause", "0"], "--pause <seconds>: the seconds are a positive number"],
    [["demo", "--shot", "../../tmp/x"], "--shot <label>: the label is lower-case letters"],
])("%j is refused by the page block before recording", (argv, sentence) => {
    expect(() => parse(argv, page, URL)).toThrow(Mistake);
    expect(() => parse(argv, page, URL)).toThrow(sentence);
});

test("the page blocks take good arguments", () => {
    expect(parse(["demo", "--pause", "1.5", "--shot", "after"], page, URL).steps).toHaveLength(2);
});
