import { SaveIcon, Trash2Icon } from 'lucide-react';
import { useState } from 'react';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { Button } from '@/components/ui/button';
import { downloadJson } from '@/lib/download';
import { strings } from '@/strings';
import { ConflictDialog } from './ConflictDialog';
import type { EditorStore } from './store';
import { isStale, type DraftSaving } from './useDraftSaving';

const text = strings.saving;

/** The Save and Discard buttons of the toolbar, with their dialogs. */
export function SaveActions({
    ruleSetId,
    store,
    saving,
    dirty,
    draftExists,
}: {
    ruleSetId: string;
    store: EditorStore;
    saving: DraftSaving;
    dirty: boolean;
    /** Whether the host has a stored draft that can be discarded. */
    draftExists: boolean;
}) {
    const [asking, setAsking] = useState(false);
    const { discard, reload } = saving;
    return (
        <>
            <Button
                size="sm"
                title={text.saveKeys}
                disabled={!dirty || saving.saving}
                onClick={saving.saveNow}
            >
                <SaveIcon aria-hidden="true" />
                {saving.saving ? text.saving : text.save}
            </Button>
            <ConfirmDialog
                open={asking}
                onOpenChange={(next) => {
                    discard.reset();
                    setAsking(next);
                }}
                trigger={
                    <Button variant="outline" size="sm" disabled={!draftExists || saving.saving}>
                        <Trash2Icon aria-hidden="true" />
                        {text.discard}
                    </Button>
                }
                title={text.discardTitle}
                description={text.discardDescription}
                confirmLabel={text.discard}
                destructive
                pending={discard.isPending}
                error={discard.error}
                errorTitle={text.discardFailed}
                onConfirm={() => {
                    discard.mutate(undefined, {
                        onSuccess: () => {
                            setAsking(false);
                        },
                        // A conflict has a dialog of its own.
                        onError: (error) => {
                            if (isStale(error)) {
                                setAsking(false);
                            }
                        },
                    });
                }}
            />
            <ConflictDialog
                open={saving.conflict}
                unstored={saving.conflictOnNew}
                onClose={saving.closeConflict}
                onExport={() => {
                    downloadJson(`${ruleSetId}-graph.json`, store.getState().graph);
                }}
                onReload={() => {
                    reload.mutate();
                }}
                pending={reload.isPending}
                error={reload.error}
            />
        </>
    );
}
