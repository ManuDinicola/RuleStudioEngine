import type { ReactNode } from 'react';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import {
    Dialog,
    DialogContent,
    DialogDescription,
    DialogFooter,
    DialogHeader,
    DialogTitle,
    DialogTrigger,
} from '@/components/ui/dialog';
import { strings } from '@/strings';

/**
 * Asks before an action. The caller holds whether it is open and closes it when the action succeeded; while the
 * action runs it stays open. The focus starts on Cancel and returns to the trigger.
 */
export function ConfirmDialog({
    open,
    onOpenChange,
    trigger,
    title,
    description,
    confirmLabel,
    destructive = false,
    pending = false,
    error,
    errorTitle,
    onConfirm,
    confirmDisabled = false,
    children,
}: {
    open: boolean;
    onOpenChange: (open: boolean) => void;
    trigger?: ReactNode;
    title: string;
    description: string;
    confirmLabel: string;
    destructive?: boolean;
    pending?: boolean;
    error?: Error | null;
    errorTitle?: string;
    onConfirm: () => void;
    confirmDisabled?: boolean;
    /** Fields the action needs, above the buttons. */
    children?: ReactNode;
}) {
    return (
        <Dialog
            open={open}
            onOpenChange={(next) => {
                if (!pending) {
                    onOpenChange(next);
                }
            }}
        >
            {trigger !== undefined && <DialogTrigger asChild>{trigger}</DialogTrigger>}
            <DialogContent showCloseButton={false}>
                <DialogHeader>
                    <DialogTitle>{title}</DialogTitle>
                    <DialogDescription>{description}</DialogDescription>
                </DialogHeader>
                {children}
                {error && <ProblemAlert error={error} title={errorTitle} />}
                <DialogFooter>
                    <Button
                        variant="outline"
                        disabled={pending}
                        onClick={() => {
                            onOpenChange(false);
                        }}
                    >
                        {strings.common.cancel}
                    </Button>
                    <Button
                        variant={destructive ? 'destructive' : 'default'}
                        disabled={pending || confirmDisabled}
                        onClick={onConfirm}
                    >
                        {pending ? strings.common.working : confirmLabel}
                    </Button>
                </DialogFooter>
            </DialogContent>
        </Dialog>
    );
}
