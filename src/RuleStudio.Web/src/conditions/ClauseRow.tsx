import { XIcon } from 'lucide-react';
import { Field, type FieldControl } from '@/components/Field';
import { TagInput } from '@/components/TagInput';
import { Button } from '@/components/ui/button';
import { NativeSelect } from '@/components/ui/native-select';
import { strings } from '@/strings';
import { emptyRaw, type ClauseDraft } from './draft';
import { arity, operatorsFor } from './operators';
import { findField, flatFields, type SchemaField } from './schema-fields';
import { EnumChoices, ScalarInput } from './ValueInput';

const text = strings.conditions;

/** The clause with another field: the operator and value stay while they still fit. */
function withField(fields: readonly SchemaField[], clause: ClauseDraft, path: string): ClauseDraft {
    const before = findField(fields, clause.field);
    const after = findField(fields, path);
    const allowed = after ? operatorsFor(after) : [];
    const same = before?.kind === after?.kind && allowed.includes(clause.operator);
    if (same) {
        return { ...clause, field: path };
    }
    const operator = allowed[0] ?? '';
    return { ...clause, field: path, operator, raw: emptyRaw(operator) };
}

function FieldPicker({
    fields,
    value,
    control,
    onChange,
}: {
    fields: readonly SchemaField[];
    value: string;
    control: FieldControl;
    onChange: (path: string) => void;
}) {
    const all = flatFields(fields);
    const selected = findField(fields, value)?.path ?? value;
    return (
        <NativeSelect
            {...control}
            value={selected}
            onChange={(event) => {
                onChange(event.target.value);
            }}
        >
            <option value="">{text.chooseField}</option>
            {selected !== '' && !all.some((field) => field.path === selected) && (
                <option value={selected}>{selected}</option>
            )}
            {all.map((field) => (
                <option
                    key={field.path}
                    value={field.path}
                    // An object that always has a value is only a branch of the tree.
                    disabled={operatorsFor(field).length === 0}
                >
                    {text.fieldOption(
                        '  '.repeat(field.path.split('.').length - 1) + field.path,
                        field.kind,
                    )}
                </option>
            ))}
        </NativeSelect>
    );
}

function ValueField({
    field,
    clause,
    number,
    error,
    onChange,
}: {
    field: SchemaField;
    clause: ClauseDraft;
    number: number;
    error?: string;
    onChange: (raw: ClauseDraft['raw']) => void;
}) {
    const kind = arity(clause.operator);
    const label = text.valueOf(number);
    const list = Array.isArray(clause.raw) ? clause.raw : [];
    const single = Array.isArray(clause.raw) ? '' : clause.raw;
    if (kind === 'none') {
        // A saved clause may name an operator the field no longer takes.
        return error ? <p className="text-sm text-destructive">{error}</p> : null;
    }
    return (
        <Field label={label} error={error}>
            {(control) => {
                if (kind === 'one') {
                    return (
                        <ScalarInput
                            {...control}
                            field={field}
                            value={single}
                            onChange={onChange}
                        />
                    );
                }
                if (kind === 'range') {
                    const [from = '', to = ''] = list;
                    return (
                        <div className="flex items-center gap-2">
                            <ScalarInput
                                {...control}
                                field={field}
                                value={from}
                                onChange={(value) => {
                                    onChange([value, to]);
                                }}
                            />
                            <span className="text-sm">{strings.canvas.and}</span>
                            <ScalarInput
                                aria-label={text.upperValueOf(number)}
                                aria-invalid={control['aria-invalid']}
                                aria-describedby={control['aria-describedby']}
                                field={field}
                                value={to}
                                onChange={(value) => {
                                    onChange([from, value]);
                                }}
                            />
                        </div>
                    );
                }
                if (field.kind === 'enum') {
                    return (
                        <EnumChoices
                            names={field.values}
                            chosen={list}
                            label={label}
                            control={control}
                            onChange={onChange}
                        />
                    );
                }
                return <TagInput {...control} label={label} tags={list} onChange={onChange} />;
            }}
        </Field>
    );
}

/** One clause: field, operator, and a value typed to the field. */
export function ClauseRow({
    fields,
    clause,
    number,
    errors,
    onChange,
    onRemove,
}: {
    fields: readonly SchemaField[];
    clause: ClauseDraft;
    number: number;
    errors?: { field?: string; value?: string };
    onChange: (clause: ClauseDraft) => void;
    /** Absent for the only clause: a condition needs one. */
    onRemove?: () => void;
}) {
    const field = findField(fields, clause.field);
    const operators = field ? operatorsFor(field) : [];
    const words: Partial<Record<string, string>> = strings.canvas.operators;
    return (
        <li className="space-y-3 rounded-md border p-3">
            <div className="flex items-start gap-2">
                <div className="grid flex-1 gap-3 sm:grid-cols-2">
                    <Field
                        label={text.fieldOf(number)}
                        hint={field?.nullable ? text.nullableHint : undefined}
                        error={errors?.field}
                    >
                        {(control) => (
                            <FieldPicker
                                fields={fields}
                                value={clause.field}
                                control={control}
                                onChange={(path) => {
                                    onChange(withField(fields, clause, path));
                                }}
                            />
                        )}
                    </Field>
                    <Field label={text.operatorOf(number)}>
                        {(control) => (
                            <NativeSelect
                                {...control}
                                value={clause.operator}
                                disabled={!field}
                                onChange={(event) => {
                                    const operator = event.target.value;
                                    onChange({
                                        ...clause,
                                        operator,
                                        raw:
                                            arity(operator) === arity(clause.operator)
                                                ? clause.raw
                                                : emptyRaw(operator),
                                    });
                                }}
                            >
                                {!operators.includes(clause.operator) && (
                                    <option value={clause.operator}>
                                        {clause.operator === ''
                                            ? strings.common.none
                                            : clause.operator}
                                    </option>
                                )}
                                {operators.map((operator) => (
                                    <option key={operator} value={operator}>
                                        {words[operator] ?? operator}
                                    </option>
                                ))}
                            </NativeSelect>
                        )}
                    </Field>
                </div>
                {onRemove && (
                    <Button
                        type="button"
                        variant="ghost"
                        size="icon-sm"
                        aria-label={text.removeClause(number)}
                        title={text.removeClause(number)}
                        onClick={onRemove}
                    >
                        <XIcon aria-hidden="true" />
                    </Button>
                )}
            </div>
            {field && (
                <ValueField
                    field={field}
                    clause={clause}
                    number={number}
                    error={errors?.value}
                    onChange={(raw) => {
                        onChange({ ...clause, raw });
                    }}
                />
            )}
        </li>
    );
}
