import { useEffect, useRef } from 'react';
import type { EditorStore } from './store';

const keyOwners = [
    'input',
    'textarea',
    'select',
    '[contenteditable]:not([contenteditable="false"])',
    // Monaco does not always type into a text box.
    '.monaco-editor',
    '[role="dialog"]',
    '[role="alertdialog"]',
    '[role="menu"]',
    // The checkboxes of the parameter forms are buttons.
    '[role="checkbox"]',
].join(', ');

/** Whether keys typed here belong to the element, such as a text box, a list or a dialog. */
function ownsKeys(target: EventTarget | null): boolean {
    return target instanceof Element && target.closest(keyOwners) !== null;
}

/** Does what a key stands for. Answers whether it did, so that the browser then does nothing more. */
export function handleShortcut(
    event: KeyboardEvent,
    store: EditorStore,
    save?: () => void,
): boolean {
    if (event.defaultPrevented || event.altKey) {
        return false;
    }
    // Saving works in text boxes too: the browser would save the page instead. Not behind a dialog.
    if ((event.ctrlKey || event.metaKey) && !event.shiftKey && event.key.toLowerCase() === 's') {
        const { target } = event;
        if (!(target instanceof Element && target.closest('[role="dialog"]'))) {
            save?.();
        }
        return true;
    }
    if (ownsKeys(event.target)) {
        return false;
    }
    const state = store.getState();
    if (!event.ctrlKey && !event.metaKey) {
        const { nodeIds, edgeIds } = state.selection;
        if (
            (event.key !== 'Delete' && event.key !== 'Backspace') ||
            nodeIds.length + edgeIds.length === 0
        ) {
            return false;
        }
        state.remove(nodeIds, edgeIds);
        return true;
    }

    switch (event.key.toLowerCase()) {
        case 'z':
            if (event.shiftKey) {
                state.redo();
            } else {
                state.undo();
            }
            return true;
        case 'y':
            state.redo();
            return true;
        case 'c':
            // Marked text is copied as usual.
            if (state.selection.nodeIds.length === 0 || window.getSelection()?.toString()) {
                return false;
            }
            state.copy();
            return true;
        case 'v':
            if (!state.clipboard) {
                return false;
            }
            state.paste();
            return true;
        default:
            return false;
    }
}

/** Delete, Ctrl+S, Ctrl+Z, Ctrl+Y (or Ctrl+Shift+Z), Ctrl+C and Ctrl+V, wherever the focus is on the page. */
export function useShortcuts(store: EditorStore, save: () => void) {
    // The latest, so that the listener is added once.
    const latest = useRef(save);
    useEffect(() => {
        latest.current = save;
    });
    useEffect(() => {
        const listen = (event: KeyboardEvent) => {
            const saveNow = () => {
                latest.current();
            };
            if (handleShortcut(event, store, saveNow)) {
                event.preventDefault();
            }
        };
        window.addEventListener('keydown', listen);
        return () => {
            window.removeEventListener('keydown', listen);
        };
    }, [store]);
}
