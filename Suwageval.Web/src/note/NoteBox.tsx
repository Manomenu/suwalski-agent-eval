import { Alert, Button, Textarea } from "@maniumek/suwfrontkit";
import { IconCheck, IconInfoCircle, IconNotes, IconPencil } from "@tabler/icons-react";
import { startTransition, useActionState, useRef, useState } from "react";

import { messageOf } from "../api/client";
import { NOTE_MAX_LENGTH, normalizeNote, noteProblem } from "./note";

const NOTE_SAVE_DELAY_MS = 800;

interface SaveState {
    saved: string | null;
    failure: string | null;
}

export function NoteBox({
    initial,
    save,
    placeholder,
}: {
    initial: string | null | undefined;
    save: (note: string | null) => Promise<void>;
    placeholder: string;
}) {
    const [{ saved, failure }, saveNote, saving] = useActionState(
        async (current: SaveState, note: string | null): Promise<SaveState> => {
            if (note === current.saved) return current;
            try {
                await save(note);
                return { saved: note, failure: null };
            } catch (error) {
                return { saved: current.saved, failure: messageOf(error) };
            }
        },
        { saved: normalizeNote(initial), failure: null },
    );
    const [draft, setDraft] = useState(initial ?? "");
    const [editing, setEditing] = useState(false);
    const pendingSave = useRef<ReturnType<typeof setTimeout>>(undefined);

    const wanted = normalizeNote(draft);
    const problem = noteProblem(draft);

    const changeDraft = (next: string) => {
        setDraft(next);
        clearTimeout(pendingSave.current);
        if (noteProblem(next) !== null) return;
        pendingSave.current = setTimeout(() => {
            startTransition(() => {
                saveNote(normalizeNote(next));
            });
        }, NOTE_SAVE_DELAY_MS);
    };

    if (!editing && saved === null) {
        return (
            <Button
                className="no-print w-fit"
                size="sm"
                variant="ghost"
                onClick={() => {
                    setEditing(true);
                }}
            >
                <IconNotes size={16} aria-hidden />
                Add note
            </Button>
        );
    }

    return (
        <Alert className="note-box" role="note">
            <div className="flex items-start gap-3">
                <IconInfoCircle size={18} aria-hidden className="mt-0.5 shrink-0" />
                <div className="flex min-w-0 flex-1 flex-col gap-1.5">
                    <p className="font-semibold">Note</p>
                    {editing ? (
                        <>
                            <Textarea
                                aria-label="Note"
                                placeholder={placeholder}
                                autoFocus
                                rows={3}
                                value={draft}
                                aria-invalid={problem !== null}
                                onChange={(event) => {
                                    changeDraft(event.currentTarget.value);
                                }}
                                onKeyDown={(event) => {
                                    if (event.key === "Escape") setEditing(false);
                                }}
                            />
                            {problem !== null && <p className="text-sm text-destructive">{problem}</p>}
                            <div className="flex flex-wrap items-center justify-between gap-3">
                                <div className="flex flex-wrap items-center gap-1.5">
                                    <p
                                        className={`text-xs ${!saving && failure !== null ? "text-destructive" : "text-muted-foreground"}`}
                                        role="status"
                                    >
                                        {saving
                                            ? "Saving…"
                                            : failure !== null
                                              ? `Could not save: ${failure}`
                                              : wanted === saved
                                                ? "Saved"
                                                : "Not saved yet"}
                                    </p>
                                    <p className="text-xs text-muted-foreground">
                                        · {String(draft.trim().length)} / {String(NOTE_MAX_LENGTH)}
                                    </p>
                                </div>
                                <Button
                                    size="sm"
                                    variant="outline"
                                    onClick={() => {
                                        setEditing(false);
                                    }}
                                >
                                    <IconCheck size={14} aria-hidden />
                                    Done
                                </Button>
                            </div>
                        </>
                    ) : (
                        <div className="flex items-start justify-between gap-3">
                            <p className="wrap-key text-sm whitespace-pre-wrap">{saved}</p>
                            <Button
                                className="no-print"
                                variant="ghost"
                                size="icon"
                                aria-label="Edit note"
                                onClick={() => {
                                    setEditing(true);
                                }}
                            >
                                <IconPencil size={16} aria-hidden />
                            </Button>
                        </div>
                    )}
                </div>
            </div>
        </Alert>
    );
}
