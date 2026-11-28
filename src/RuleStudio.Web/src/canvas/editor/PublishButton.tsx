import { UploadIcon } from 'lucide-react';
import { useState } from 'react';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import { PublishDialog } from './PublishDialog';
import type { DraftSaving } from './useDraftSaving';

/** The Publish button of the toolbar, for Publishers, with its dialog. */
export function PublishButton({
    ruleSetId,
    saving,
    fourEyes,
}: {
    ruleSetId: string;
    saving: DraftSaving;
    fourEyes: boolean;
}) {
    const [open, setOpen] = useState(false);
    return (
        <>
            <Button
                size="sm"
                className="bg-emerald-700 hover:bg-emerald-800"
                disabled={saving.saving || saving.conflict}
                onClick={() => {
                    setOpen(true);
                }}
            >
                <UploadIcon aria-hidden="true" />
                {strings.publish.open}
            </Button>
            {open && (
                <PublishDialog
                    ruleSetId={ruleSetId}
                    saving={saving}
                    fourEyes={fourEyes}
                    onClose={() => {
                        setOpen(false);
                    }}
                />
            )}
        </>
    );
}
