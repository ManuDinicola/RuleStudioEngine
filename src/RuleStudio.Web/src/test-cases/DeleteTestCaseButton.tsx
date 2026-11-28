import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { api } from '@/api/client';
import { ConfirmDialog } from '@/components/ConfirmDialog';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import { testCasesKey, type TestCase } from './queries';

const text = strings.testCases;

/** Deletes a test case, after asking. */
export function DeleteTestCaseButton({
    ruleSetId,
    testCase,
}: {
    ruleSetId: string;
    testCase: TestCase;
}) {
    const [open, setOpen] = useState(false);
    const queryClient = useQueryClient();
    const remove = useMutation({
        mutationFn: () =>
            api.DELETE('/api/v1/rule-sets/{id}/test-cases/{caseId}', {
                params: { path: { id: ruleSetId, caseId: testCase.id } },
            }),
        onSuccess: () => {
            setOpen(false);
        },
        // Also after a refusal: it may be gone by now.
        onSettled: () => {
            void queryClient.invalidateQueries({ queryKey: testCasesKey(ruleSetId) });
            void queryClient.invalidateQueries({ queryKey: ['validation', ruleSetId] });
        },
    });
    return (
        <ConfirmDialog
            open={open}
            onOpenChange={(next) => {
                remove.reset();
                setOpen(next);
            }}
            trigger={
                <Button variant="ghost" size="sm" aria-label={text.deleteLabel(testCase.name)}>
                    {text.delete}
                </Button>
            }
            title={text.deleteTitle}
            description={text.deleteDescription(testCase.name)}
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
