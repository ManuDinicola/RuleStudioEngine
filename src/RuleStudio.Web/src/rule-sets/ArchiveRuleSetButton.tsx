import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ArchiveIcon } from 'lucide-react';
import { useState } from 'react';
import { api } from '@/api/client';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import { ruleSetsKey, type RuleSetListItem } from './queries';

const text = strings.archive;

/** Archives a rule set, after asking. */
export function ArchiveRuleSetButton({ ruleSet }: { ruleSet: RuleSetListItem }) {
    const [open, setOpen] = useState(false);
    const queryClient = useQueryClient();
    const archive = useMutation({
        mutationFn: () =>
            api.POST('/api/v1/rule-sets/{id}/archive', { params: { path: { id: ruleSet.id } } }),
        // On success the row goes, and the dialog with it. Also after a refusal: it may be archived by now.
        onSettled: () => queryClient.invalidateQueries({ queryKey: ruleSetsKey }),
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
                    aria-label={text.label(ruleSet.name)}
                    title={text.label(ruleSet.name)}
                >
                    <ArchiveIcon aria-hidden="true" />
                </Button>
            }
            title={text.title}
            description={text.description(ruleSet.name)}
            confirmLabel={text.confirm}
            destructive
            pending={archive.isPending}
            error={archive.error}
            errorTitle={text.failed}
            onConfirm={() => {
                archive.mutate(undefined, {
                    onSuccess: () => {
                        setOpen(false);
                    },
                });
            }}
        />
    );
}
