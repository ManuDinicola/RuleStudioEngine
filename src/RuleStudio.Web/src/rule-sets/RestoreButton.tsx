import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ArchiveRestoreIcon } from 'lucide-react';
import { useState } from 'react';
import { useNavigate } from 'react-router';
import { api } from '@/api/client';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import { draftQuery, ruleSetsKey, type Draft } from './queries';

const text = strings.lifecycle;

/**
 * Copies a version into the draft and opens the editor. It asks when that replaces a stored draft. The restore names the
 * tag of the draft that was read just before, so that it never replaces one that someone saved since.
 */
export function RestoreButton({
    ruleSetId,
    version,
    onError,
}: {
    ruleSetId: string;
    version: number;
    onError: (error: Error) => void;
}) {
    const [replaced, setReplaced] = useState<Draft | null>(null);
    const queryClient = useQueryClient();
    const navigate = useNavigate();
    const restore = useMutation({
        mutationFn: (etag: string) =>
            api.POST('/api/v1/rule-sets/{id}/versions/{version}/restore', {
                params: { path: { id: ruleSetId, version }, header: { 'If-Match': etag } },
            }),
        onSuccess: async () => {
            await navigate(`/rule-sets/${ruleSetId}`);
        },
        onSettled: () => {
            void queryClient.invalidateQueries({ queryKey: ruleSetsKey });
        },
    });
    const start = useMutation({
        mutationFn: () => queryClient.query({ ...draftQuery(ruleSetId), staleTime: 0 }),
        onSuccess: (draft) => {
            if (draft.exists) {
                setReplaced(draft);
            } else {
                restore.mutate(draft.etag, { onError });
            }
        },
        onError,
    });

    return (
        <>
            <Button
                variant="ghost"
                size="sm"
                aria-label={text.restoreLabel(version)}
                disabled={start.isPending || restore.isPending}
                onClick={() => {
                    restore.reset();
                    start.mutate();
                }}
            >
                <ArchiveRestoreIcon aria-hidden="true" />
                {text.restore}
            </Button>
            <ConfirmDialog
                open={replaced !== null}
                onOpenChange={() => {
                    setReplaced(null);
                }}
                title={text.replaceTitle}
                description={text.replaceDescription(version, replaced?.updatedBy ?? '')}
                confirmLabel={text.replace}
                destructive
                pending={restore.isPending}
                error={restore.error}
                errorTitle={text.restoreFailed(version)}
                onConfirm={() => {
                    if (replaced) {
                        restore.mutate(replaced.etag);
                    }
                }}
            />
        </>
    );
}
