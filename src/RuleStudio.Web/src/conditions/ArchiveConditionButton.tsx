import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ArchiveIcon } from 'lucide-react';
import { useState } from 'react';
import { api } from '@/api/client';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import { conditionKey, conditionListKey, type ConditionItem } from './queries';

const text = strings.conditions;

/** Archives a condition that no rule set uses, after asking. */
export function ArchiveConditionButton({ condition }: { condition: ConditionItem }) {
    const [open, setOpen] = useState(false);
    const queryClient = useQueryClient();
    const archive = useMutation({
        mutationFn: () =>
            api.POST('/api/v1/conditions/{id}/archive', {
                params: { path: { id: condition.id } },
            }),
        // Also after a refusal: it may be used or archived by now.
        onSettled: () =>
            Promise.all([
                queryClient.invalidateQueries({ queryKey: conditionListKey }),
                queryClient.invalidateQueries({ queryKey: conditionKey(condition.id) }),
            ]),
    });
    return (
        <ConfirmDialog
            open={open}
            onOpenChange={(next) => {
                archive.reset();
                setOpen(next);
            }}
            trigger={
                <Button
                    variant="ghost"
                    size="icon-sm"
                    className="text-muted-foreground hover:text-destructive"
                    aria-label={text.archiveLabel(condition.name)}
                    title={text.archiveLabel(condition.name)}
                >
                    <ArchiveIcon aria-hidden="true" />
                </Button>
            }
            title={text.archiveTitle}
            description={text.archiveDescription(condition.name)}
            confirmLabel={text.archive}
            destructive
            pending={archive.isPending}
            error={archive.error}
            errorTitle={text.archiveFailed}
            onConfirm={() => {
                archive.mutate();
            }}
        />
    );
}
