import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { api } from '@/api/client';
import { ContextProblemAlert } from '@/components/ContextProblemAlert';
import { Field } from '@/components/Field';
import { Button } from '@/components/ui/button';
import {
    Dialog,
    DialogContent,
    DialogDescription,
    DialogFooter,
    DialogHeader,
    DialogTitle,
} from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { NativeSelect } from '@/components/ui/native-select';
import { strings } from '@/strings';
import { bodyWithContext } from './parse-context';

const text = strings.testRun;

/** Stores the context as a test case of the rule set (SPEC 2 section 6.6). Mounted while it is open. */
export function SaveTestCaseDialog({
    ruleSetId,
    context,
    decision,
    onSaved,
    onClose,
}: {
    ruleSetId: string;
    context: string;
    /** What a run of this context decided, if it was run. */
    decision: boolean | null | undefined;
    onSaved: (name: string) => void;
    onClose: () => void;
}) {
    const [name, setName] = useState('');
    const [expected, setExpected] = useState(typeof decision === 'boolean' ? String(decision) : '');
    const queryClient = useQueryClient();
    const save = useMutation({
        mutationFn: async (members: { name: string; expectedDecision: boolean }) => {
            await api.POST('/api/v1/rule-sets/{id}/test-cases', {
                params: { path: { id: ruleSetId } },
                body: { ...members, context: null },
                bodySerializer: () => bodyWithContext(members, context),
            });
        },
        gcTime: 0,
        onSuccess: (_, members) => {
            // The warning that there are no test cases goes away.
            void queryClient.invalidateQueries({ queryKey: ['validation', ruleSetId] });
            onSaved(members.name);
            onClose();
        },
    });
    const incomplete = name.trim() === '' || expected === '';

    return (
        <Dialog
            open
            onOpenChange={(open) => {
                if (!open) {
                    onClose();
                }
            }}
        >
            <DialogContent>
                <DialogHeader>
                    <DialogTitle>{text.saveTitle}</DialogTitle>
                    <DialogDescription>{text.saveDescription}</DialogDescription>
                </DialogHeader>
                <form
                    noValidate
                    className="space-y-4"
                    onSubmit={(event) => {
                        event.preventDefault();
                        if (!incomplete && !save.isPending) {
                            save.mutate({
                                name: name.trim(),
                                expectedDecision: expected === 'true',
                            });
                        }
                    }}
                >
                    <Field label={text.name}>
                        {(control) => (
                            <Input
                                {...control}
                                value={name}
                                maxLength={200}
                                autoComplete="off"
                                onChange={(event) => {
                                    setName(event.target.value);
                                }}
                            />
                        )}
                    </Field>
                    <Field label={text.expected}>
                        {(control) => (
                            <NativeSelect
                                {...control}
                                value={expected}
                                onChange={(event) => {
                                    setExpected(event.target.value);
                                }}
                            >
                                <option value="" disabled>
                                    {text.choose}
                                </option>
                                <option value="true">{strings.canvas.true}</option>
                                <option value="false">{strings.canvas.false}</option>
                            </NativeSelect>
                        )}
                    </Field>
                    {save.error && (
                        <ContextProblemAlert title={text.saveFailed} error={save.error} />
                    )}
                    <DialogFooter>
                        <Button type="button" variant="outline" onClick={onClose}>
                            {strings.common.cancel}
                        </Button>
                        <Button type="submit" disabled={incomplete || save.isPending}>
                            {save.isPending ? strings.common.working : text.save}
                        </Button>
                    </DialogFooter>
                </form>
            </DialogContent>
        </Dialog>
    );
}
