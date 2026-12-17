import type { Locator, Page } from "@playwright/test";

import { NAME } from "../parse.ts";
import { arg, type Blocks } from "./block.ts";

const TYPING_DELAY_MS = 45;
const MARK_MS = 450;

async function shown(target: Locator, what: string): Promise<void> {
    await target
        .first()
        .waitFor({ state: "visible" })
        .catch(() => {
            throw new Error(`${what} is not on the screen`);
        });
}

async function mark(page: Page, target: Locator): Promise<void> {
    await target.scrollIntoViewIfNeeded();
    const box = await target.boundingBox();
    if (box === null) return;
    await page.evaluate(
        ({ x, y, ms }) => {
            const ring = document.createElement("div");
            ring.style.cssText = `position:fixed;left:${x - 14}px;top:${y - 14}px;width:28px;height:28px;border-radius:50%;border:3px solid #e8590c;background:rgb(232 89 12 / 25%);pointer-events:none;z-index:2147483647`;
            document.body.append(ring);
            ring.animate(
                [
                    { transform: "scale(.4)", opacity: 1 },
                    { transform: "scale(1.5)", opacity: 0 },
                ],
                { duration: ms, fill: "forwards" },
            );
            setTimeout(() => {
                ring.remove();
            }, ms);
        },
        { x: box.x + box.width / 2, y: box.y + box.height / 2, ms: MARK_MS },
    );
    await page.waitForTimeout(MARK_MS);
}

export const page = {
    open: {
        args: ["path"],
        does: "go to a path of the app, such as /",
        run: async (stage, args) => {
            await stage.page.goto(arg(args, 0));
        },
    },
    fill: {
        args: ["label", "text"],
        does: "type a text into the field with this label, key by key",
        run: async (stage, args) => {
            const field = stage.page.getByLabel(arg(args, 0), { exact: true });
            await shown(field, `a field labelled "${arg(args, 0)}"`);
            await mark(stage.page, field);
            await field.clear();
            await field.pressSequentially(arg(args, 1), { delay: TYPING_DELAY_MS });
        },
    },
    press: {
        args: ["key"],
        does: "press a key in the focused field, such as Enter or Escape",
        run: async (stage, args) => {
            await stage.page.keyboard.press(arg(args, 0));
        },
    },
    click: {
        args: ["name"],
        does: "click the button or the link with this name",
        run: async (stage, args) => {
            const name = arg(args, 0);
            const target = stage.page.getByRole("button", { name, exact: true }).or(stage.page.getByRole("link", { name, exact: true }));
            await shown(target, `a button or a link named "${name}"`);
            await mark(stage.page, target);
            await target.click();
        },
    },
    see: {
        args: ["text"],
        does: "wait until this exact text is on the screen; the recording fails when it never shows",
        run: async (stage, args) => {
            await shown(stage.page.getByText(arg(args, 0), { exact: true }), `the text "${arg(args, 0)}"`);
        },
    },
    pause: {
        args: ["seconds"],
        does: "hold the picture, so the viewer can read the screen",
        refuse: (args) => {
            const seconds = Number(arg(args, 0));
            return Number.isFinite(seconds) && seconds > 0 ? undefined : "the seconds are a positive number, such as 2 or 1.5";
        },
        run: async (stage, args) => {
            await stage.page.waitForTimeout(Number(arg(args, 0)) * 1000);
        },
    },
    reload: {
        args: [],
        does: "reload the page, to show that what was saved is still there",
        run: async (stage) => {
            await stage.page.reload();
        },
    },
    shot: {
        args: ["label"],
        does: "save a screenshot of this moment beside the video, as <name>-<label>.png",
        refuse: (args) => (NAME.test(arg(args, 0)) ? undefined : "the label is lower-case letters, digits and hyphens, such as after"),
        run: async (stage, args) => {
            await stage.shot(arg(args, 0));
        },
    },
} satisfies Blocks;
