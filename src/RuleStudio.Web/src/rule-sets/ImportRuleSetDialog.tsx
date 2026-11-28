import { useMutation, useQueryClient } from '@tanstack/react-query';
import { FileUpIcon } from 'lucide-react';
import { useState } from 'react';
import { useNavigate } from 'react-router';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import { asObject } from '@/conditions/schema-fields';
import { Field } from '@/components/Field';
import { JsonEditor } from '@/components/json-editor/JsonEditor';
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
import { Input } from '@/components/ui/input';
import { Textarea } from '@/components/ui/textarea';
import { strings } from '@/strings';
import { ruleSetsKey } from './queries';
import { validateNewRuleSet } from './validate';

const text = strings.importRuleSet;
const fields = strings.ruleSets.fields;

function isObject(json: string): boolean {
    try {
        return asObject(JSON.parse(json)) !== undefined;
    } catch {
        return false;
    }
}

/** The button that creates a rule set from a rule-set definition, and its dialog. The new rule set is opened. */
export function ImportRuleSetDialog() {
    const [open, setOpen] = useState(false);
    const [id, setId] = useState('');
    const [name, setName] = useState('');
    const [description, setDescription] = useState('');
    const [definition, setDefinition] = useState('');
    // Errors appear with the first attempt to send, and then follow the typing.
    const [attempted, setAttempted] = useState(false);
    // The definition names the context schema itself.
    const errors = attempted
        ? validateNewRuleSet({ id, name, description, contextSchema: 'any' })
        : {};
    const navigate = useNavigate();
    const queryClient = useQueryClient();
    const send = useMutation({
        mutationFn: async () => {
            const head = {
                id,
                name: name.trim(),
                description: description.trim() === '' ? null : description.trim(),
            };
            return expectData(
                await api.POST('/api/v1/rule-sets/import', {
                    body: { ...head, definition: null },
                    // The definition as it was typed: parsing it would round large and very precise numbers.
                    bodySerializer: () =>
                        `${JSON.stringify(head).slice(0, -1)},"definition":${definition}}`,
                }),
            );
        },
        onSuccess: async (created) => {
            void queryClient.invalidateQueries({ queryKey: ruleSetsKey });
            // The import can add conditions.
            void queryClient.invalidateQueries({ queryKey: ['condition-list'] });
            void queryClient.invalidateQueries({ queryKey: ['conditions'] });
            await navigate(`/rule-sets/${created.id}`);
        },
    });

    // While it is being imported the dialog stays: closing would not stop it.
    function change(next: boolean) {
        if (!send.isPending) {
            send.reset();
            setId('');
            setName('');
            setDescription('');
            setDefinition('');
            setAttempted(false);
            setOpen(next);
        }
    }

    return (
        <Dialog open={open} onOpenChange={change}>
            <DialogTrigger asChild>
                <Button variant="outline">
                    <FileUpIcon aria-hidden="true" />
                    {text.open}
                </Button>
            </DialogTrigger>
            <DialogContent className="max-h-[calc(100vh-2rem)] overflow-y-auto sm:max-w-2xl">
                <DialogHeader>
                    <DialogTitle>{text.title}</DialogTitle>
                    <DialogDescription>{text.description}</DialogDescription>
                </DialogHeader>
                <form
                    noValidate
                    className="space-y-4"
                    onSubmit={(event) => {
                        event.preventDefault();
                        setAttempted(true);
                        const found = validateNewRuleSet({
                            id,
                            name,
                            description,
                            contextSchema: 'any',
                        });
                        if (
                            Object.keys(found).length === 0 &&
                            isObject(definition) &&
                            !send.isPending
                        ) {
                            send.mutate();
                        }
                    }}
                >
                    <Field label={fields.id} hint={strings.ruleSets.idHint} error={errors.id}>
                        {(control) => (
                            <Input
                                {...control}
                                maxLength={100}
                                autoComplete="off"
                                spellCheck={false}
                                className="font-mono"
                                value={id}
                                onChange={(event) => {
                                    setId(event.target.value);
                                }}
                            />
                        )}
                    </Field>
                    <Field label={fields.name} error={errors.name}>
                        {(control) => (
                            <Input
                                {...control}
                                maxLength={200}
                                autoComplete="off"
                                value={name}
                                onChange={(event) => {
                                    setName(event.target.value);
                                }}
                            />
                        )}
                    </Field>
                    <Field label={fields.description}>
                        {(control) => (
                            <Textarea
                                {...control}
                                maxLength={2000}
                                value={description}
                                onChange={(event) => {
                                    setDescription(event.target.value);
                                }}
                            />
                        )}
                    </Field>
                    <div className="space-y-2">
                        {/* The editor carries this name itself. */}
                        <p aria-hidden="true" className="text-sm font-medium">
                            {text.definition}
                        </p>
                        <JsonEditor
                            className="h-48"
                            label={text.definition}
                            value={definition}
                            onChange={setDefinition}
                        />
                    </div>
                    {attempted && !isObject(definition) && (
                        <p role="alert" className="text-sm text-destructive">
                            {text.notObject}
                        </p>
                    )}
                    {send.error && <ProblemAlert title={text.failed} error={send.error} />}
                    <DialogFooter>
                        <Button
                            type="button"
                            variant="outline"
                            disabled={send.isPending}
                            onClick={() => {
                                change(false);
                            }}
                        >
                            {strings.common.cancel}
                        </Button>
                        <Button type="submit" disabled={send.isPending}>
                            {send.isPending ? strings.common.working : text.submit}
                        </Button>
                    </DialogFooter>
                </form>
            </DialogContent>
        </Dialog>
    );
}
