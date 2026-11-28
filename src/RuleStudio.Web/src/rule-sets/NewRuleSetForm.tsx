import { useRef, useState } from 'react';
import type { components } from '@/api/schema';
import { Field } from '@/components/Field';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import { DialogFooter } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { NativeSelect } from '@/components/ui/native-select';
import { Textarea } from '@/components/ui/textarea';
import { strings } from '@/strings';
import { useContextSchemas } from './queries';
import { validateNewRuleSet, type NewRuleSetValues } from './validate';

const text = strings.ruleSets;

export function NewRuleSetForm({
    pending,
    error,
    onSubmit,
    onCancel,
}: {
    pending: boolean;
    error: Error | null;
    onSubmit: (body: components['schemas']['NewRuleSet']) => void;
    onCancel: () => void;
}) {
    const schemas = useContextSchemas();
    const [values, setValues] = useState<NewRuleSetValues>({
        id: '',
        name: '',
        description: '',
        contextSchema: '',
    });
    // Errors appear with the first attempt to send, and then follow the typing.
    const [attempted, setAttempted] = useState(false);
    const errors = attempted ? validateNewRuleSet(values) : {};
    const form = useRef<HTMLFormElement>(null);

    const set = (member: keyof NewRuleSetValues) => (event: { target: { value: string } }) => {
        const { value } = event.target;
        setValues((current) => ({ ...current, [member]: value }));
    };

    function submit() {
        setAttempted(true);
        const first = Object.keys(validateNewRuleSet(values))[0];
        if (first !== undefined) {
            form.current?.querySelector<HTMLElement>(`[name="${first}"]`)?.focus();
            return;
        }
        const description = values.description.trim();
        onSubmit({
            id: values.id,
            name: values.name.trim(),
            description: description === '' ? null : description,
            contextSchema: values.contextSchema,
        });
    }

    return (
        <form
            ref={form}
            noValidate
            className="space-y-4"
            onSubmit={(event) => {
                event.preventDefault();
                submit();
            }}
        >
            <Field label={text.fields.id} hint={text.idHint} error={errors.id}>
                {(control) => (
                    <Input
                        {...control}
                        name="id"
                        maxLength={100}
                        autoComplete="off"
                        spellCheck={false}
                        className="font-mono"
                        value={values.id}
                        onChange={set('id')}
                    />
                )}
            </Field>
            <Field label={text.fields.name} error={errors.name}>
                {(control) => (
                    <Input
                        {...control}
                        name="name"
                        maxLength={200}
                        autoComplete="off"
                        value={values.name}
                        onChange={set('name')}
                    />
                )}
            </Field>
            <Field label={text.fields.description}>
                {(control) => (
                    <Textarea
                        {...control}
                        name="description"
                        maxLength={2000}
                        value={values.description}
                        onChange={set('description')}
                    />
                )}
            </Field>
            <Field label={text.fields.contextSchema} error={errors.contextSchema}>
                {(control) => (
                    <NativeSelect
                        {...control}
                        name="contextSchema"
                        value={values.contextSchema}
                        onChange={set('contextSchema')}
                    >
                        <option value="">
                            {schemas.isPending ? strings.app.loading : text.chooseSchema}
                        </option>
                        {schemas.data?.map((schema) => (
                            <option key={schema.id} value={schema.id}>
                                {schema.name}
                            </option>
                        ))}
                    </NativeSelect>
                )}
            </Field>
            {schemas.error && (
                <ProblemAlert
                    title={text.schemasFailed}
                    error={schemas.error}
                    onRetry={() => void schemas.refetch()}
                />
            )}
            {error && <ProblemAlert title={text.createFailed} error={error} />}
            <DialogFooter>
                <Button type="button" variant="outline" disabled={pending} onClick={onCancel}>
                    {strings.common.cancel}
                </Button>
                <Button type="submit" disabled={pending}>
                    {pending ? strings.common.working : text.submit}
                </Button>
            </DialogFooter>
        </form>
    );
}
