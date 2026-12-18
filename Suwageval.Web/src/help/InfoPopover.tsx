import { useCallback, useState, type ReactNode } from "react";

const INFO_ICON = (
    <svg viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth="1.5" aria-hidden="true" className="size-3.5">
        <circle cx="8" cy="8" r="6.75" />
        <path d="M8 7.25v4M8 4.5v.5" strokeLinecap="round" />
    </svg>
);

export function InfoPopover({ about, children }: { about: string; children: ReactNode }) {
    const [open, setOpen] = useState(false);
    const closeOnOutsideOrEscape = useCallback((dialog: HTMLDivElement) => {
        const root = dialog.parentElement;
        const close = (event: Event) => {
            if (event instanceof KeyboardEvent ? event.key === "Escape" : !root?.contains(event.target as Node)) setOpen(false);
        };
        document.addEventListener("pointerdown", close);
        document.addEventListener("keydown", close);
        return () => {
            document.removeEventListener("pointerdown", close);
            document.removeEventListener("keydown", close);
        };
    }, []);

    return (
        <span className="no-print relative inline-flex">
            <button
                type="button"
                aria-label={`About ${about}`}
                aria-expanded={open}
                onClick={() => {
                    setOpen(!open);
                }}
                className="inline-flex size-5 shrink-0 cursor-help items-center justify-center rounded-full text-muted-foreground outline-none hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring/50"
            >
                {INFO_ICON}
            </button>
            {open && (
                <div
                    ref={closeOnOutsideOrEscape}
                    role="dialog"
                    aria-label={about}
                    className="absolute bottom-full left-0 z-[60] mb-2 flex w-80 max-w-[90vw] flex-col gap-2 rounded-md border border-border bg-secondary px-3 py-2 text-sm font-normal text-secondary-foreground shadow-md"
                >
                    {children}
                </div>
            )}
        </span>
    );
}
