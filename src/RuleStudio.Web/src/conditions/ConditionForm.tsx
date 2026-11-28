import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useEffect, useId, useRef, useState } from 'react';
import { flushSync } from 'react-dom';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import { clauseSummary } from '@/canvas/values';
import { Field } from '@/components/Field';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import { DialogFooter } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { NativeSelect } from '@/components/ui/native-select';
import { Textarea } from '@/components/ui/textarea';
import { useContextSchemas } from '@/rule-sets/queries';
import { strings } from '@/strings';
import { ClauseRow } from './ClauseRow';
import {
    draftErrors,
    hasErrors,
    maxClauses,
    newClause,
    toClause,
    type ClauseDraft,
    type ConditionDraft,
} from './draft';
import { conditionKey, conditionListKey, type ConditionDetail } from './queries';
import { QuickTest } from './QuickTest';
import { schemaFields } from './schema-fields';
import { Usages } from './Usages';

const text = strings.conditions;

/** The content of the condition editor, once what it starts from is there. */
export function ConditionForm({
    mode,
    initial,
    schemaFixed,
    readOnly,
    onPending,
    onEdited,
    onSaved,
    onCancel,
}: {
    mode: 'create' | 'edit';
    initial: ConditionDraft;
    /** The context schema cannot be chosen: it is the condition's, or the caller's. */
    schemaFixed: boolean;
    readOnly: boolean;
    onPending: (pending: boolean) => void;
    /** Told whether something was changed, which closing the editor would discard. */
    onEdited: (edited: boolean) => void;
    onSaved: (id: string, version: number) => void;
    onCancel: () => void;
}) {
    const schemas = useContextSchemas();
    const queryClient = useQueryClient();
    const [start] = useState(initial);
    const [draft, setDraft] = useState(start);
    const edited = !readOnly && draft !== start;
    useEffect(() => {
        onEdited(edited);
    }, [edited, onEdited]);
    // Errors appear with the first attempt to save, and then follow the typing.
    const [attempted, setAttempted] = useState(false);
    const form = useRef<HTMLFormElement>(null);
    const formId = useId();
    const create = mode === 'create';

    const schema = schemas.data?.find((known) => known.id === draft.contextSchema);
    const fields = schemaFields(schema?.jsonSchema);
    const errors = attempted ? draftErrors(fields, draft, create) : { clauses: {} };
    const clauses = draft.clauses.map((clause) => toClause(fields, clause));

    const save = useMutation({
        mutationFn: async () => {
            const description = draft.description.trim();
            const content = {
                name: draft.name.trim(),
                description: description === '' ? null : description,
                match: draft.match,
                clauses,
            };
            const comment = draft.comment.trim();
            return expectData<ConditionDetail>(
                create
                    ? await api.POST('/api/v1/conditions', {
                          body: { ...content, id: draft.id, contextSchema: draft.contextSchema },
                      })
                    : await api.POST('/api/v1/conditions/{id}/versions', {
                          params: { path: { id: draft.id } },
                          body: { ...content, comment: comment === '' ? null : comment },
                      }),
            );
        },
        onMutate: () => {
            onPending(true);
        },
        onSuccess: (detail) => {
            // Before the caller hears of the new version, so that it can show it.
            queryClient.setQueryData(conditionKey(detail.id), detail);
            void queryClient.invalidateQueries({ queryKey: conditionListKey });
            void queryClient.invalidateQueries({
                queryKey: [...conditionKey(detail.id), 'usages'],
            });
            onPending(false);
            onSaved(detail.id, detail.latestVersion);
        },
        onError: () => {
            onPending(false);
        },
    });

    function submit() {
        if (!schema && draft.contextSchema !== '') {
            return;
        }
        // The marks must be on the page before the first of them gets the focus.
        flushSync(() => {
            setAttempted(true);
        });
        if (hasErrors(draftErrors(fields, draft, create))) {
            form.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus();
            return;
        }
        save.mutate();
    }

    const set =
        (member: 'id' | 'name' | 'description' | 'match' | 'comment') =>
        (event: { target: { value: string } }) => {
            const { value } = event.target;
            setDraft((current) => ({ ...current, [member]: value }));
        };

    function setClauses(change: (current: ClauseDraft[]) => ClauseDraft[]) {
        setDraft((current) => ({ ...current, clauses: change(current.clauses) }));
    }

    return (
        <div className="space-y-6">
            <form
                ref={form}
                id={formId}
                noValidate
                onSubmit={(event) => {
                    event.preventDefault();
                    submit();
                }}
            >
                <fieldset disabled={readOnly} className="min-w-0 space-y-4">
                    <div className="grid gap-4 sm:grid-cols-2">
                        <Field label={text.name} error={errors.name}>
                            {(control) => (
                                <Input
                                    {...control}
                                    maxLength={200}
                                    autoComplete="off"
                                    value={draft.name}
                                    onChange={set('name')}
                                />
                            )}
                        </Field>
                        <Field
                            label={text.id}
                            hint={create ? strings.ruleSets.idHint : undefined}
                            error={errors.id}
                        >
                            {(control) => (
                                <Input
                                    {...control}
                                    maxLength={100}
                                    autoComplete="off"
                                    spellCheck={false}
                                    className="font-mono"
                                    readOnly={!create}
                                    value={draft.id}
                                    onChange={set('id')}
                                />
                            )}
                        </Field>
                    </div>
                    <Field label={text.description}>
                        {(control) => (
                            <Textarea
                                {...control}
                                maxLength={2000}
                                value={draft.description}
                                onChange={set('description')}
                            />
                        )}
                    </Field>
                    <div className="grid gap-4 sm:grid-cols-2">
                        <Field label={text.contextSchema} error={errors.contextSchema}>
                            {(control) => (
                                <NativeSelect
                                    {...control}
                                    disabled={schemaFixed}
                                    value={draft.contextSchema}
                                    onChange={(event) => {
                                        const contextSchema = event.target.value;
                                        // The fields of one schema mean nothing in another.
                                        setDraft((current) => ({
                                            ...current,
                                            contextSchema,
                                            clauses: [newClause()],
                                        }));
                                    }}
                                >
                                    <option value="">
                                        {schemas.isPending
                                            ? strings.app.loading
                                            : strings.ruleSets.chooseSchema}
                                    </option>
                                    {draft.contextSchema !== '' && !schema && (
                                        <option value={draft.contextSchema}>
                                            {draft.contextSchema}
                                        </option>
                                    )}
                                    {schemas.data?.map((known) => (
                                        <option key={known.id} value={known.id}>
                                            {known.name}
                                        </option>
                                    ))}
                                </NativeSelect>
                            )}
                        </Field>
                        <Field label={text.match}>
                            {(control) => (
                                <NativeSelect
                                    {...control}
                                    value={draft.match}
                                    onChange={set('match')}
                                >
                                    <option value="all">{text.all}</option>
                                    <option value="any">{text.any}</option>
                                </NativeSelect>
                            )}
                        </Field>
                    </div>
                    {schemas.error && (
                        <ProblemAlert
                            title={strings.ruleSets.schemasFailed}
                            error={schemas.error}
                            onRetry={() => void schemas.refetch()}
                        />
                    )}
                    {schema && (
                        <>
                            <ol aria-label={text.clauses} className="space-y-3">
                                {draft.clauses.map((clause, index) => (
                                    <ClauseRow
                                        key={clause.key}
                                        fields={fields}
                                        clause={clause}
                                        number={index + 1}
                                        errors={errors.clauses[clause.key]}
                                        onChange={(next) => {
                                            setClauses((all) =>
                                                all.map((one) =>
                                                    one.key === next.key ? next : one,
                                                ),
                                            );
                                        }}
                                        onRemove={
                                            readOnly || draft.clauses.length === 1
                                                ? undefined
                                                : () => {
                                                      setClauses((all) =>
                                                          all.filter(
                                                              (one) => one.key !== clause.key,
                                                          ),
                                                      );
                                                  }
                                        }
                                    />
                                ))}
                            </ol>
                            {!readOnly && (
                                <Button
                                    type="button"
                                    variant="outline"
                                    size="sm"
                                    disabled={draft.clauses.length >= maxClauses}
                                    onClick={() => {
                                        setClauses((all) => [...all, newClause()]);
                                    }}
                                >
                                    {text.addClause}
                                </Button>
                            )}
                            <p className="rounded-md bg-muted px-3 py-2 font-mono text-sm break-words">
                                <span className="sr-only">{text.preview} </span>
                                <span data-testid="sentence">
                                    {clauses.some((clause) => clause.field !== '')
                                        ? clauseSummary({
                                              id: draft.id,
                                              name: draft.name,
                                              version: 0,
                                              match: draft.match,
                                              clauses,
                                          })
                                        : strings.common.none}
                                </span>
                            </p>
                        </>
                    )}
                    {!create && !readOnly && (
                        <Field label={text.comment}>
                            {(control) => (
                                <Input
                                    {...control}
                                    maxLength={2000}
                                    value={draft.comment}
                                    onChange={set('comment')}
                                />
                            )}
                        </Field>
                    )}
                </fieldset>
            </form>
            {schema && <QuickTest draft={draft} fields={fields} jsonSchema={schema.jsonSchema} />}
            {!create && <Usages conditionId={draft.id} />}
            {save.error && <ProblemAlert title={text.saveFailed} error={save.error} />}
            <DialogFooter>
                <Button
                    type="button"
                    variant="outline"
                    disabled={save.isPending}
                    onClick={onCancel}
                >
                    {readOnly ? strings.common.close : strings.common.cancel}
                </Button>
                {!readOnly && (
                    <Button type="submit" form={formId} disabled={save.isPending}>
                        {save.isPending
                            ? strings.saving.saving
                            : create
                              ? strings.saving.save
                              : text.saveVersion}
                    </Button>
                )}
            </DialogFooter>
        </div>
    );
}
