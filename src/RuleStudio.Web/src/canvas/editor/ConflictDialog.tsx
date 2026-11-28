import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import {
    Dialog,
    DialogContent,
    DialogDescription,
    DialogFooter,
    DialogHeader,
    DialogTitle,
} from '@/components/ui/dialog';
import { strings } from '@/strings';

const text = strings.saving;

/**
 * Someone else saved the draft first, or, when there was no stored draft, changed what it starts from: keep the own
 * graph as a file, then load what is there now.
 */
export function ConflictDialog({
    open,
    unstored,
    onClose,
    onExport,
    onReload,
    pending,
    error,
}: {
    open: boolean;
    /** Whether the refused save was of a draft that was not stored. */
    unstored: boolean;
    onClose: () => void;
    onExport: () => void;
    onReload: () => void;
    pending: boolean;
    error: Error | null;
}) {
    return (
        <Dialog
            open={open}
            onOpenChange={(next) => {
                if (!next && !pending) {
                    onClose();
                }
            }}
        >
            <DialogContent showCloseButton={false}>
                <DialogHeader>
                    <DialogTitle>{unstored ? text.changedTitle : text.conflictTitle}</DialogTitle>
                    <DialogDescription>
                        {unstored ? text.changedDescription : text.conflictDescription}
                    </DialogDescription>
                </DialogHeader>
                {error && <ProblemAlert title={text.reloadFailed} error={error} />}
                <DialogFooter>
                    <Button variant="ghost" disabled={pending} onClick={onClose}>
                        {strings.common.cancel}
                    </Button>
                    <Button variant="outline" onClick={onExport}>
                        {text.exportMine}
                    </Button>
                    <Button disabled={pending} onClick={onReload}>
                        {pending ? strings.common.working : text.reload}
                    </Button>
                </DialogFooter>
            </DialogContent>
        </Dialog>
    );
}
