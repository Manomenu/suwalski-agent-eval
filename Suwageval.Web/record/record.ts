import { mkdir } from "node:fs/promises";
import path from "node:path";

import { chromium } from "@playwright/test";

import { BLOCKS, GROUPS } from "./blocks/index.ts";
import { Mistake, parse, type Plan, usage } from "./parse.ts";

const DEFAULT_URL = "http://127.0.0.1:3230";
const SIZE = { width: 960, height: 600 };
const BEAT_MS = 700;
const STEP_TIMEOUT_MS = 5000;
const ROOT = path.resolve(import.meta.dirname, "../..");

const MODES = {
    record: {
        folder: ".artifacts/record",
        video: true,
        makes: "Records an interaction with the app running locally as a video, for a page the owner reads (a PR proof, a recap).",
        thing: "recording",
        example: 'just record open-agent --open / --click "my-agent" --see "my-agent" --shot after',
        files: `  .artifacts/record/<name>.webm           the video, ${SIZE.width}x${SIZE.height}, one short beat between blocks
  .artifacts/record/<name>-<label>.png    one screenshot per --shot
  A click and a typed field get an orange ring, so the viewer sees where it happened.
  A block that fails (a text that never shows, a button that is not there) stops the recording
  and the command fails, saving what it got as <name>-failed.webm: fix the blocks or the app,
  never present that video.`,
        twice: "Record the same blocks twice: once on master (before), once on your branch (after), under two names.",
        other: "A still picture is enough? just screenshot takes the same blocks and saves only pictures.",
    },
    screenshot: {
        folder: ".artifacts/screenshot",
        video: false,
        makes: "Takes a picture of a state of the app running locally, for a page the owner reads (a PR proof, a recap).",
        thing: "screenshot",
        example: "just screenshot agents --open /",
        files: `  .artifacts/screenshot/<name>.png           the screen after the last block, ${SIZE.width}x${SIZE.height}
  .artifacts/screenshot/<name>-<label>.png   one more per --shot, for the states on the way
  A block that fails (a text that never shows, a button that is not there) stops the walk and the
  command fails without the final picture: fix the blocks or the app.`,
        twice: "Take the same blocks twice: once on master (before), once on your branch (after), under two names.",
        other: "The page should show the interaction itself? just record takes the same blocks and saves a video.",
    },
} as const;

type Mode = keyof typeof MODES;

function help(mode: Mode): string {
    const { makes, thing, example, files, twice, other } = MODES[mode];
    const blocks = GROUPS.map(
        (group) =>
            `  ${group.title}\n` +
            Object.entries(group.blocks)
                .map(([id, block]) => `    ${usage(id, block.args).padEnd(26)} ${block.does}`)
                .join("\n"),
    ).join("\n\n");
    return `usage: just ${mode} <name> [--url <address>] --<block> [arguments] --<block> [arguments] ...

${makes}

Not a test
  A ${thing} proves nothing to the gate and never runs in CI: the tests do that. It asserts nothing,
  it only shows. Its files go into a page and nowhere else, so never add one to the test suite,
  and never read a ${thing} that worked as a check that passed.

The idea
  A ${thing} is a row of blocks. A block is one thing a person does or sees on the page:
  open a path, type into a field, click a button, wait for a text. You pick the blocks that
  show exactly the interaction your change is about, in the order a person would do them,
  so every ${thing} is made for its page and none is a fixed tour of the app.

  ${example}

Blocks
${blocks}

What you get
${files}
  A field, a button and a link are found by the name a person reads, the text exactly as on the screen.

Before you start
  The app must run on this machine: just tmux-dev start (web on ${DEFAULT_URL}), or pass --url
  for another local address. Never point it at a deployed app.
  The ${thing} shows the data that is there: use texts of your own, and never real customer data.
  --see passes on a text already on the screen: wait for a text the page did not show before.

Before and after
  ${twice}

Into the page
  Copy the files into media/ beside the page and show them with the page's block for them
  (media-pair in a PR proof). Say in one line that they are local, made with just ${mode}, not CI's.
  ${other}

A new block
  just record and just screenshot share their blocks. A block that any page can use goes to
  record/blocks/page.ts; a block that knows one feature goes to that feature's file in
  record/blocks/, built from the page blocks, and a new file is listed in record/blocks/index.ts.
  A block has its arguments' names, one line of what it does (this help prints it) and what it
  does to the page. Add a block when two runs would repeat the same row of blocks, or when no
  block can do the action yet.`;
}

async function answers(url: string): Promise<boolean> {
    try {
        await fetch(url, { signal: AbortSignal.timeout(3000) });
        return true;
    } catch {
        return false;
    }
}

function made(mode: Mode, name: string, failed: boolean): string {
    const file = !MODES[mode].video ? `${name}.png` : failed ? `${name}-failed.webm` : `${name}.webm`;
    return path.join(MODES[mode].folder, file);
}

async function run(mode: Mode, plan: Plan): Promise<string | null> {
    const folder = path.join(ROOT, MODES[mode].folder);
    const video = MODES[mode].video;
    await mkdir(folder, { recursive: true });
    const browser = await chromium.launch();
    const context = await browser.newContext({
        baseURL: plan.url,
        viewport: SIZE,
        ...(video ? { recordVideo: { dir: folder, size: SIZE } } : {}),
    });
    context.setDefaultTimeout(STEP_TIMEOUT_MS);
    const page = await context.newPage();
    const stage = {
        page,
        shot: async (label: string) => {
            await page.screenshot({ path: path.join(folder, `${plan.name}-${label}.png`) });
        },
    };
    let failure: string | null = null;
    for (const step of plan.steps) {
        try {
            await BLOCKS[step.block]?.run(stage, step.args);
            if (video) await page.waitForTimeout(BEAT_MS);
        } catch (error) {
            const reason = error instanceof Error ? (error.message.split("\n")[0] ?? "") : String(error);
            failure = `${[`--${step.block}`, ...step.args].join(" ")} failed: ${reason}`;
            break;
        }
    }
    if (!video && failure === null) {
        await page.waitForLoadState("networkidle");
        await page.screenshot({ path: path.join(ROOT, made(mode, plan.name, false)) });
    }
    const recorded = page.video();
    await context.close();
    await recorded?.saveAs(path.join(ROOT, made(mode, plan.name, failure !== null)));
    await recorded?.delete();
    await browser.close();
    return failure;
}

async function main(mode: Mode, argv: readonly string[]): Promise<number> {
    if (argv.length === 0 || argv.includes("--help") || argv.includes("-h")) {
        console.log(help(mode));
        return 0;
    }
    let plan: Plan;
    try {
        plan = parse(argv, BLOCKS, DEFAULT_URL);
    } catch (error) {
        if (!(error instanceof Mistake)) throw error;
        console.error(`${error.message}\n(just ${mode} --help explains the blocks)`);
        return 2;
    }
    if (!(await answers(plan.url))) {
        console.error(`Nothing answers at ${plan.url}: start the app with just tmux-dev start, or pass --url <address>`);
        return 2;
    }
    const failure = await run(mode, plan);
    if (failure !== null) {
        const left = MODES[mode].video
            ? `The video stops there (${made(mode, plan.name, true)}; a good ${plan.name}.webm stays)`
            : "No final picture was taken";
        console.error(`${failure}\n${left}: fix the blocks or the app and run it again.`);
        return 1;
    }
    console.log(`${made(mode, plan.name, false)} (${plan.steps.length} blocks); the pictures of --shot are beside it`);
    return 0;
}

const [mode, ...argv] = process.argv.slice(2);
if (mode !== "record" && mode !== "screenshot")
    throw new Error("the first argument is the mode, record or screenshot: run it through just");
process.exitCode = await main(mode, argv);
