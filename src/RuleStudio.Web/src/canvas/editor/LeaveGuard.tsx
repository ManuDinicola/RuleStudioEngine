import { useCallback, useEffect } from 'react';
import { useBlocker, type BlockerFunction } from 'react-router';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { strings } from '@/strings';
import type { EditorStore } from './store';

const text = strings.saving;

/** Asks before unsaved changes are lost: by closing or reloading the page, or by going to another page of the app. */
export function LeaveGuard({ store, dirty }: { store: EditorStore; dirty: boolean }) {
    const blocker = useBlocker(
        useCallback<BlockerFunction>(
            ({ currentLocation, nextLocation }) =>
                store.getState().dirty && currentLocation.pathname !== nextLocation.pathname,
            [store],
        ),
    );

    useEffect(() => {
        if (!dirty) {
            return;
        }
        // The browser words the question itself.
        const ask = (event: BeforeUnloadEvent) => {
            event.preventDefault();
        };
        window.addEventListener('beforeunload', ask);
        return () => {
            window.removeEventListener('beforeunload', ask);
        };
    }, [dirty]);

    return (
        <ConfirmDialog
            open={blocker.state === 'blocked'}
            onOpenChange={(open) => {
                if (!open && blocker.state === 'blocked') {
                    blocker.reset();
                }
            }}
            title={text.leaveTitle}
            description={text.leaveDescription}
            confirmLabel={text.leave}
            destructive
            onConfirm={() => {
                blocker.proceed?.();
            }}
        />
    );
}
