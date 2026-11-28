import { useEffect } from 'react';
import type { EditorStore } from './store';

const keyOwners = [
    'input',
    'textarea',
    'select',
    '[contenteditable]:not([contenteditable="false"])',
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
export function handleShortcut(event: KeyboardEvent, store: EditorStore): boolean {
    if (event.defaultPrevented || event.altKey || ownsKeys(event.target)) {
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

/** Delete, Ctrl+Z, Ctrl+Y (or Ctrl+Shift+Z), Ctrl+C and Ctrl+V, wherever the focus is on the page. */
export function useShortcuts(store: EditorStore) {
    useEffect(() => {
        const listen = (event: KeyboardEvent) => {
            if (handleShortcut(event, store)) {
                event.preventDefault();
            }
        };
        window.addEventListener('keydown', listen);
        return () => {
            window.removeEventListener('keydown', listen);
        };
    }, [store]);
}
