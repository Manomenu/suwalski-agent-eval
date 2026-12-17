import type { Blocks } from "./blocks/block.ts";

interface Step {
    block: string;
    args: readonly string[];
}

export interface Plan {
    name: string;
    url: string;
    steps: readonly Step[];
}

export class Mistake extends Error {}

export const NAME = /^[a-z0-9][a-z0-9-]*$/;

export function usage(block: string, names: readonly string[]): string {
    return [`--${block}`, ...names.map((name) => `<${name}>`)].join(" ");
}

export function parse(argv: readonly string[], blocks: Blocks, defaultUrl: string): Plan {
    const [name, ...rest] = argv;
    if (name === undefined || !NAME.test(name)) {
        throw new Mistake(
            "The first argument names the recording in lower-case letters, digits and hyphens: just record open-agent --open /",
        );
    }
    let url = defaultUrl;
    const steps: Step[] = [];
    let index = 0;
    while (index < rest.length) {
        const flag = rest[index] ?? "";
        const end = rest.findIndex((word, at) => at > index && (word === "--url" || (word.startsWith("--") && word.slice(2) in blocks)));
        const args = rest.slice(index + 1, end === -1 ? rest.length : end);
        index += 1 + args.length;
        if (!flag.startsWith("--")) {
            throw new Mistake(`"${flag}" belongs to no block: every block starts with its name, such as --open /`);
        }
        const id = flag.slice(2);
        if (id === "url") {
            const [address] = args;
            if (address === undefined || args.length !== 1) throw new Mistake("--url takes one address: --url http://127.0.0.1:3230");
            url = address;
            continue;
        }
        const block = blocks[id];
        if (block === undefined) {
            throw new Mistake(`There is no block --${id}: just record --help lists the blocks and says how to add one`);
        }
        if (args.length !== block.args.length) {
            throw new Mistake(
                `${usage(id, block.args)} takes ${block.args.length} argument(s), got ${args.length}: quote a text with spaces`,
            );
        }
        const problem = block.refuse?.(args);
        if (problem !== undefined) throw new Mistake(`${usage(id, block.args)}: ${problem}`);
        steps.push({ block: id, args });
    }
    if (steps.length === 0) throw new Mistake("A recording needs at least one block: just record open-agent --open /");
    return { name, url, steps };
}
