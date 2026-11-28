import { randomPart } from '@/canvas/editor/ids';
import { slug } from '@/rule-sets/validate';
import { strings } from '@/strings';
import { toValue, type RawValue } from './clause-value';
import { arity } from './operators';
import { asObject, findField, type SchemaField } from './schema-fields';
import { valueError } from './value-error';

/** The most clauses a condition may have (SPEC 2 section 5.1). */
export const maxClauses = 20;

/** A clause as it is edited. */
export interface ClauseDraft {
    key: string;
    field: string;
    operator: string;
    raw: RawValue;
}

export interface ConditionDraft {
    id: string;
    name: string;
    description: string;
    contextSchema: string;
    match: string;
    clauses: ClauseDraft[];
    comment: string;
}

export interface DraftErrors {
    id?: string;
    name?: string;
    contextSchema?: string;
    /** By clause key. */
    clauses: Partial<Record<string, { field?: string; value?: string }>>;
}

export function emptyRaw(operator: string): RawValue {
    const kind = arity(operator);
    return kind === 'list' ? [] : kind === 'range' ? ['', ''] : '';
}

export function newClause(): ClauseDraft {
    return { key: randomPart(), field: '', operator: '', raw: '' };
}

function asText(value: unknown): string {
    if (typeof value === 'string') {
        return value;
    }
    return value === undefined || value === null ? '' : JSON.stringify(value);
}

/** The clauses of a saved version, ready to edit. */
export function clauseDrafts(clauses: unknown): ClauseDraft[] {
    return (Array.isArray(clauses) ? (clauses as unknown[]) : []).map((clause) => {
        const { field, operator, value } = asObject(clause) ?? {};
        const name = asText(operator);
        return {
            key: randomPart(),
            field: asText(field),
            operator: name,
            raw: Array.isArray(value)
                ? value.map(asText)
                : value === undefined
                  ? emptyRaw(name)
                  : asText(value),
        };
    });
}

/** A clause as the host takes it. */
export function toClause(fields: readonly SchemaField[], clause: ClauseDraft) {
    const value = toValue(findField(fields, clause.field), clause.operator, clause.raw);
    return {
        field: clause.field,
        operator: clause.operator,
        ...(value === undefined ? {} : { value }),
    };
}

export function clauseErrors(
    fields: readonly SchemaField[],
    clauses: readonly ClauseDraft[],
): DraftErrors['clauses'] {
    const errors: DraftErrors['clauses'] = {};
    for (const clause of clauses) {
        const field = findField(fields, clause.field);
        if (!field) {
            errors[clause.key] = {
                field:
                    clause.field === ''
                        ? strings.conditions.errors.field
                        : strings.conditions.errors.unknownField(clause.field),
            };
            continue;
        }
        const value = valueError(field, clause.operator, toClause(fields, clause).value);
        if (value !== undefined) {
            errors[clause.key] = { value };
        }
    }
    return errors;
}

/** What stops a draft from being saved. The host and the engine check everything again. */
export function draftErrors(
    fields: readonly SchemaField[],
    draft: ConditionDraft,
    create: boolean,
): DraftErrors {
    const { required, slug: notSlug } = strings.ruleSets.errors;
    const errors: DraftErrors = { clauses: clauseErrors(fields, draft.clauses) };
    if (create && !slug.test(draft.id)) {
        errors.id = draft.id === '' ? required : notSlug;
    }
    if (draft.name.trim() === '') {
        errors.name = required;
    }
    if (draft.contextSchema === '') {
        errors.contextSchema = required;
    }
    return errors;
}

export function hasErrors({ clauses, ...members }: DraftErrors): boolean {
    return Object.keys(members).length > 0 || Object.keys(clauses).length > 0;
}
