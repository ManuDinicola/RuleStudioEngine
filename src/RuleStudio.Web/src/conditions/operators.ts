import type { FieldKind, SchemaField } from './schema-fields';

const numeric = ['eq', 'neq', 'lt', 'lte', 'gt', 'gte', 'between', 'in', 'notIn'];
const temporal = ['before', 'after', 'onOrBefore', 'onOrAfter', 'between'];

const byKind: Record<FieldKind, readonly string[]> = {
    integer: numeric,
    number: numeric,
    string: ['eq', 'neq', 'startsWith', 'endsWith', 'contains', 'in', 'notIn'],
    enum: ['eq', 'neq', 'in', 'notIn'],
    date: temporal,
    'date-time': temporal,
    boolean: ['isTrue', 'isFalse'],
    object: [],
};

/** The operators valid for a field (SPEC 2 section 5.2). */
export function operatorsFor(field: SchemaField): string[] {
    return [...byKind[field.kind], ...(field.nullable ? ['isNull', 'isNotNull'] : [])];
}

const withoutValue = new Set(['isTrue', 'isFalse', 'isNull', 'isNotNull']);

/** What an operator takes: nothing, one value, two bounds or a list. */
export function arity(operator: string): 'none' | 'one' | 'range' | 'list' {
    if (withoutValue.has(operator)) {
        return 'none';
    }
    if (operator === 'between') {
        return 'range';
    }
    return operator === 'in' || operator === 'notIn' ? 'list' : 'one';
}
