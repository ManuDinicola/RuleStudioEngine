import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Trash2Icon } from 'lucide-react';
import { useState } from 'react';
import { api } from '@/api/client';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import { ruleSetsKey, type RuleSetListItem } from './queries';

const text = strings.ruleSets;

/** Deletes a rule set that was never published, after asking. */
export function DeleteRuleSetButton({ ruleSet }: { ruleSet: RuleSetListItem }) {
    const [open, setOpen] = useState(false);
    const queryClient = useQueryClient();
    const remove = useMutation({
        mutationFn: () =>
            api.DELETE('/api/v1/rule-sets/{id}', { params: { path: { id: ruleSet.id } } }),
        // Also after a refusal: the rule set may have been deleted or published meanwhile. On success the row goes,
        // and the dialog with it.
        onSettled: () => queryClient.invalidateQueries({ queryKey: ruleSetsKey }),
    });
    return (
        <ConfirmDialog
            open={open}
            onOpenChange={(next) => {
                remove.reset();
                setOpen(next);
            }}
            trigger={
                <Button
                    variant="ghost"
                    size="icon-sm"
                    className="text-muted-foreground hover:text-destructive"
                    aria-label={text.deleteLabel(ruleSet.name)}
                    title={text.deleteLabel(ruleSet.name)}
                >
                    <Trash2Icon aria-hidden="true" />
                </Button>
            }
            title={text.deleteTitle}
            description={text.deleteDescription(ruleSet.name)}
            confirmLabel={text.delete}
            destructive
            pending={remove.isPending}
            error={remove.error}
            errorTitle={text.deleteFailed}
            onConfirm={() => {
                remove.mutate();
            }}
        />
    );
}
