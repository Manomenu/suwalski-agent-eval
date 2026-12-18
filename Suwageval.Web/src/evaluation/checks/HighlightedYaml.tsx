import { Suspense, use } from "react";

import { hangingIndents } from "./hangingIndent";
import { DEFINITION_THEME, loadHighlighter } from "./highlighter";

const PRE_STYLE = "margin:0;white-space:pre-wrap;overflow-wrap:anywhere";
const PRE_CLASS = "rounded-md p-3 font-mono text-sm";

const highlightedByYaml = new Map<string, Promise<string | null>>();

function highlightedHtml(yaml: string): Promise<string | null> {
    let html = highlightedByYaml.get(yaml);
    if (html === undefined) {
        html = loadHighlighter()
            .then((highlighter) => {
                const hangs = hangingIndents(yaml.split("\n"));
                return highlighter.codeToHtml(yaml, {
                    lang: "yaml",
                    theme: DEFINITION_THEME,
                    transformers: [
                        {
                            pre(node) {
                                node.properties.style = `${String(node.properties.style)};${PRE_STYLE}`;
                                node.properties["class"] = `${String(node.properties["class"])} ${PRE_CLASS}`;
                            },
                            code(node) {
                                node.children = node.children.filter((child) => child.type !== "text");
                            },
                            line(node, line) {
                                const hang = hangs[line - 1] ?? 0;
                                node.properties.style = `display:block;padding-left:${String(hang)}ch;text-indent:-${String(hang)}ch`;
                            },
                        },
                    ],
                });
            })
            .catch(() => {
                highlightedByYaml.delete(yaml);
                return null;
            });
        highlightedByYaml.set(yaml, html);
    }
    return html;
}

export function HighlightedYaml({ yaml }: { yaml: string }) {
    return (
        <Suspense fallback={<PlainYaml yaml={yaml} failed={false} />}>
            <Highlighted yaml={yaml} />
        </Suspense>
    );
}

function Highlighted({ yaml }: { yaml: string }) {
    const html = use(highlightedHtml(yaml));
    if (html === null) return <PlainYaml yaml={yaml} failed />;
    return <div dangerouslySetInnerHTML={{ __html: html }} />;
}

function PlainYaml({ yaml, failed }: { yaml: string; failed: boolean }) {
    return (
        <>
            <pre className="overflow-x-auto rounded-md bg-secondary p-3 font-mono text-[13px] whitespace-pre-wrap wrap-anywhere">
                {yaml}
            </pre>
            {failed && <p className="mt-2.5 text-xs text-muted-foreground">Syntax highlighting could not be loaded.</p>}
        </>
    );
}
