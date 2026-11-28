import { useEffect, useRef } from 'react';

/** What is needed of the Monaco editor. */
interface TextEditor {
    getValue: () => string;
    setValue: (text: string) => void;
}

/**
 * Keeps the editor's text and `value` the same without losing typing. `value` follows what was typed with a delay, so a
 * `value` the editor itself has reported is only that echo and leaves the text alone. Any other `value` comes from
 * outside and replaces the text, which is then not reported as typed.
 */
export function useTextSync(value: string, onChange: (value: string) => void) {
    const editor = useRef<TextEditor | null>(null);
    /** What was reported and has not come back as `value` yet, oldest first. */
    const pending = useRef<string[]>([]);
    const replacing = useRef(false);
    const latest = useRef(value);

    function show(text: string) {
        if (editor.current && editor.current.getValue() !== text) {
            replacing.current = true;
            editor.current.setValue(text);
            replacing.current = false;
        }
    }

    useEffect(() => {
        latest.current = value;
        const echo = pending.current.indexOf(value);
        if (echo >= 0) {
            // React may skip values between two renders: those older than this one will not come either.
            pending.current.splice(0, echo + 1);
        } else {
            pending.current = [];
            show(value);
        }
    }, [value]);

    return {
        onMount: (mounted: TextEditor) => {
            editor.current = mounted;
            // `value` may have changed while the editor was loading.
            show(latest.current);
        },
        onChange: (next: string | undefined) => {
            if (!replacing.current) {
                pending.current.push(next ?? '');
                onChange(next ?? '');
            }
        },
    };
}
