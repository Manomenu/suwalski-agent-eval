import type { Page } from "@playwright/test";

interface Stage {
    page: Page;
    shot: (label: string) => Promise<void>;
}

interface Block {
    args: readonly string[];
    does: string;
    refuse?: (args: readonly string[]) => string | undefined;
    run: (stage: Stage, args: readonly string[]) => Promise<void>;
}

export type Blocks = Readonly<Record<string, Block>>;

export function arg(args: readonly string[], index: number): string {
    return args[index] ?? "";
}
