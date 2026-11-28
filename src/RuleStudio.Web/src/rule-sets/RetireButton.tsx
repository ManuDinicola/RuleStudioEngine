import { useMutation, useQueryClient } from '@tanstack/react-query';
import { CircleStopIcon } from 'lucide-react';
import { useState } from 'react';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import type { components } from '@/api/schema';
import { isComment } from '@/components/comment';
import { CommentField } from '@/components/CommentField';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import { ruleSetsKey } from './queries';
import { retireOutcome } from './retire-outcome';

const text = strings.lifecycle;

/** Retires a published version, after saying which version is active then and asking why. */
export function RetireButton({
    ruleSetId,
    version,
    versions,
    onOpen,
    onRetired,
}: {
    ruleSetId: string;
    version: number;
    versions: components['schemas']['RuleSetVersionResponse'][];
    /** Called when the dialog opens: what it says should be current. */
    onOpen: () => void;
    onRetired: (message: string) => void;
}) {
    const [open, setOpen] = useState(false);
    const [comment, setComment] = useState('');
    const queryClient = useQueryClient();
    const retire = useMutation({
        mutationFn: async () =>
            expectData(
                await api.POST('/api/v1/rule-sets/{id}/versions/{version}/retire', {
                    params: { path: { id: ruleSetId, version } },
                    body: { comment: comment.trim() },
                }),
            ),
        onSuccess: ({ activeVersion }) => {
            setOpen(false);
            onRetired(text.retired(version, activeVersion));
        },
        // Also after a refusal: it may be retired by now.
        onSettled: () => queryClient.invalidateQueries({ queryKey: ruleSetsKey }),
    });

    return (
        <ConfirmDialog
            open={open}
            onOpenChange={(next) => {
                retire.reset();
                setComment('');
                setOpen(next);
                if (next) {
                    onOpen();
                }
            }}
            trigger={
                <Button variant="ghost" size="sm" aria-label={text.retireLabel(version)}>
                    <CircleStopIcon aria-hidden="true" />
                    {text.retire}
                </Button>
            }
            title={text.retireTitle(version)}
            description={text.retireDescription(retireOutcome(versions, version))}
            confirmLabel={text.retire}
            confirmDisabled={!isComment(comment)}
            destructive
            pending={retire.isPending}
            error={retire.error}
            errorTitle={text.retireFailed}
            onConfirm={() => {
                retire.mutate();
            }}
        >
            <CommentField
                label={text.comment}
                hint={text.commentHint}
                value={comment}
                onChange={setComment}
            />
        </ConfirmDialog>
    );
}
