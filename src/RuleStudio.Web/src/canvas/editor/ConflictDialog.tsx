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

/** Someone else saved the draft first: keep the own graph as a file, then load theirs. */
export function ConflictDialog({
    open,
    onClose,
    onExport,
    onReload,
    pending,
    error,
}: {
    open: boolean;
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
                    <DialogTitle>{text.conflictTitle}</DialogTitle>
                    <DialogDescription>{text.conflictDescription}</DialogDescription>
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
