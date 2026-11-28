import { useMutation } from '@tanstack/react-query';
import { useState } from 'react';
import { ApiError } from '@/api/api-error';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import { Field } from '@/components/Field';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { NativeSelect } from '@/components/ui/native-select';
import { slug } from '@/rule-sets/validate';
import { strings } from '@/strings';
import { toScalar } from './clause-value';
import { clauseErrors, toClause, type ConditionDraft } from './draft';
import { exampleContext, quickTestContext } from './example-context';
import { asObject, findField, type SchemaField } from './schema-fields';
import { scalarError } from './value-error';
import { ScalarInput } from './ValueInput';

const text = strings.conditions.test;

/** The example's value of a field, as the placeholder of an empty box. */
function exampleOf(context: unknown, path: string): string {
    const value = path
        .split('.')
        .reduce<unknown>((parent, name) => asObject(parent)?.[name], context);
    return value === undefined || value === null ? '' : JSON.stringify(value);
}

function entryError(field: SchemaField, value: string): string | undefined {
    return value === '' || field.kind === 'object' || field.kind === 'boolean'
        ? undefined
        : scalarError(field, toScalar(field, value));
}

/** Tries the definition as it stands on values entered for its fields (SPEC 2 section 6.5, ruling R11). */
export function QuickTest({
    draft,
    fields,
    jsonSchema,
}: {
    draft: ConditionDraft;
    fields: readonly SchemaField[];
    jsonSchema: unknown;
}) {
    const [values, setValues] = useState<Partial<Record<string, string>>>({});
    const [attempted, setAttempted] = useState(false);
    const used = [
        ...new Set(draft.clauses.flatMap((clause) => findField(fields, clause.field) ?? [])),
    ];
    const entries = used.map((field) => [field, values[field.path] ?? ''] as const);
    const body = {
        contextSchema: draft.contextSchema,
        match: draft.match,
        clauses: draft.clauses.map((clause) => toClause(fields, clause)),
        context: quickTestContext(jsonSchema, entries),
    };
    // An answer is shown only for what it was asked about.
    const asked = JSON.stringify(body);
    const run = useMutation({
        mutationFn: async (request: { body: typeof body; asked: string }) =>
            expectData(
                await api.POST('/api/v1/conditions/{id}/evaluate', {
                    // A definition that is not saved yet has no id of its own; the host only needs a valid one.
                    params: { path: { id: slug.test(draft.id) ? draft.id : 'unsaved' } },
                    body: request.body,
                }),
            ),
    });
    const current = run.variables?.asked === asked;
    const incomplete = Object.keys(clauseErrors(fields, draft.clauses)).length > 0;
    const invalid = entries.some(([field, value]) => entryError(field, value) !== undefined);

    return (
        <section aria-labelledby="quick-test">
            <form
                noValidate
                className="space-y-3"
                onSubmit={(event) => {
                    event.preventDefault();
                    setAttempted(true);
                    if (!incomplete && !invalid) {
                        run.mutate({ body, asked });
                    }
                }}
            >
                <h3 id="quick-test" className="font-semibold">
                    {text.title}
                </h3>
                <p className="text-xs text-muted-foreground">{text.hint}</p>
                <div className="grid gap-3 sm:grid-cols-2">
                    {entries.map(([field, value]) => (
                        <Field
                            key={field.path}
                            label={field.path}
                            error={attempted ? entryError(field, value) : undefined}
                        >
                            {(control) => {
                                const change = (next: string) => {
                                    setValues((all) => ({ ...all, [field.path]: next }));
                                };
                                const none = field.empty === 'never' ? undefined : text.noValue;
                                if (field.kind === 'boolean' || field.kind === 'object') {
                                    return (
                                        <NativeSelect
                                            {...control}
                                            value={value}
                                            onChange={(event) => {
                                                change(event.target.value);
                                            }}
                                        >
                                            <option value="">
                                                {none ??
                                                    text.example(
                                                        exampleOf(
                                                            exampleContext(jsonSchema),
                                                            field.path,
                                                        ),
                                                    )}
                                            </option>
                                            {field.kind === 'object' ? (
                                                <option value="present">{text.hasValue}</option>
                                            ) : (
                                                <>
                                                    <option value="true">true</option>
                                                    <option value="false">false</option>
                                                </>
                                            )}
                                        </NativeSelect>
                                    );
                                }
                                return (
                                    <ScalarInput
                                        {...control}
                                        field={field}
                                        value={value}
                                        placeholder={
                                            none ??
                                            text.example(
                                                exampleOf(exampleContext(jsonSchema), field.path),
                                            )
                                        }
                                        onChange={change}
                                    />
                                );
                            }}
                        </Field>
                    ))}
                </div>
                {attempted && incomplete && (
                    <p role="alert" className="text-sm text-destructive">
                        {text.incomplete}
                    </p>
                )}
                <Button type="submit" variant="outline" disabled={run.isPending}>
                    {run.isPending ? strings.common.working : text.run}
                </Button>
                <div aria-live="polite">
                    {current && run.data && (
                        <p className="flex items-center gap-2 text-sm">
                            <Badge variant={run.data.result ? 'default' : 'secondary'}>
                                {run.data.result ? strings.canvas.true : strings.canvas.false}
                            </Badge>
                            <span>{run.data.reason}</span>
                        </p>
                    )}
                </div>
                {current && run.error && <TestError error={run.error} />}
            </form>
        </section>
    );
}

/** Also lists the members of a context the engine refused. */
function TestError({ error }: { error: Error }) {
    const errors = error instanceof ApiError ? asObject(error.body)?.errors : undefined;
    return (
        <>
            <ProblemAlert title={text.failed} error={error} />
            {Array.isArray(errors) && (
                <ul className="list-disc pl-5 text-sm text-destructive">
                    {(errors as { field?: string; message?: string }[]).map((one, index) => (
                        <li key={index}>
                            {one.field}: {one.message}
                        </li>
                    ))}
                </ul>
            )}
        </>
    );
}
