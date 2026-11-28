import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { api } from '@/api/client';
import { bodyWithContext, contextError } from '@/canvas/editor/test-run/parse-context';
import { ContextProblemAlert } from '@/components/ContextProblemAlert';
import { Field } from '@/components/Field';
import { JsonEditor } from '@/components/json-editor/JsonEditor';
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
import { testCasesKey } from './queries';

const text = strings.testRun;

/**
 * Creates a test case, or replaces the one with `caseId`. With `editContext` the context can be changed here; without
 * it, the given one is stored (SPEC 2 section 6.6). Mounted while it is open.
 */
export function TestCaseDialog({
    ruleSetId,
    caseId,
    title,
    description,
    initialName = '',
    initialExpected,
    context: initialContext,
    editContext,
    onSaved,
    onClose,
}: {
    ruleSetId: string;
    caseId?: string;
    title: string;
    description: string;
    initialName?: string;
    initialExpected?: boolean | null;
    context: string;
    /** The context schema the editor checks against. */
    editContext?: { schema: unknown };
    onSaved?: (name: string) => void;
    onClose: () => void;
}) {
    const [name, setName] = useState(initialName);
    const [expected, setExpected] = useState(
        typeof initialExpected === 'boolean' ? String(initialExpected) : '',
    );
    const [typed, setTyped] = useState<string | null>(null);
    // Until something is typed, the given one: an example may arrive after the dialog opened.
    const context = typed ?? initialContext;
    /** Whether Escape was pressed on something typed, which it does not discard. */
    const [kept, setKept] = useState(false);
    const [attempted, setAttempted] = useState(false);
    const invalid = attempted ? contextError(context) : undefined;
    const queryClient = useQueryClient();
    const save = useMutation({
        mutationFn: async (members: { name: string; expectedDecision: boolean }) => {
            const body = { ...members, context: null };
            const bodySerializer = () => bodyWithContext(members, context);
            if (caseId === undefined) {
                await api.POST('/api/v1/rule-sets/{id}/test-cases', {
                    params: { path: { id: ruleSetId } },
                    body,
                    bodySerializer,
                });
            } else {
                await api.PUT('/api/v1/rule-sets/{id}/test-cases/{caseId}', {
                    params: { path: { id: ruleSetId, caseId } },
                    body,
                    bodySerializer,
                });
            }
        },
        gcTime: 0,
        onSuccess: (_, members) => {
            onSaved?.(members.name);
            onClose();
        },
        // Also after a refusal: the case may be gone or changed by now.
        onSettled: () => {
            void queryClient.invalidateQueries({ queryKey: testCasesKey(ruleSetId) });
            // The warning that there are no test cases comes and goes.
            void queryClient.invalidateQueries({ queryKey: ['validation', ruleSetId] });
        },
    });
    const incomplete = name.trim() === '' || expected === '';
    const edited =
        context !== initialContext ||
        name !== initialName ||
        expected !== (typeof initialExpected === 'boolean' ? String(initialExpected) : '');

    return (
        <Dialog
            open
            onOpenChange={(open) => {
                if (!open && !save.isPending) {
                    onClose();
                }
            }}
        >
            <DialogContent
                className={editContext && 'max-h-[calc(100vh-2rem)] overflow-auto sm:max-w-2xl'}
                showCloseButton={!save.isPending}
                // Neither a click beside the dialog nor Escape may throw away what was typed.
                onInteractOutside={(event) => {
                    event.preventDefault();
                }}
                onEscapeKeyDown={(event) => {
                    if (edited || save.isPending) {
                        event.preventDefault();
                        setKept(true);
                    }
                }}
            >
                <DialogHeader>
                    <DialogTitle>{title}</DialogTitle>
                    <DialogDescription>{description}</DialogDescription>
                </DialogHeader>
                <form
                    noValidate
                    className="space-y-4"
                    onSubmit={(event) => {
                        event.preventDefault();
                        setAttempted(true);
                        if (!incomplete && !save.isPending && contextError(context) === undefined) {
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
                    {editContext && (
                        <JsonEditor
                            className="h-56"
                            label={text.context}
                            value={context}
                            schema={editContext.schema}
                            onChange={setTyped}
                        />
                    )}
                    {invalid && (
                        <p role="alert" className="text-sm text-destructive">
                            {invalid}
                        </p>
                    )}
                    {save.error && (
                        <ContextProblemAlert title={text.saveFailed} error={save.error} />
                    )}
                    <p role="status" className="text-sm text-muted-foreground empty:hidden">
                        {kept && edited ? strings.common.keptOpen : ''}
                    </p>
                    <DialogFooter>
                        <Button
                            type="button"
                            variant="outline"
                            disabled={save.isPending}
                            onClick={onClose}
                        >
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
