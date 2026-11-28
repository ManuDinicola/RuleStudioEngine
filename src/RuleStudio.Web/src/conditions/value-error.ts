import { strings } from '@/strings';
import { isExact, jsonNumber } from './clause-value';
import { arity, operatorsFor } from './operators';
import type { SchemaField } from './schema-fields';

const text = strings.conditions.errors;

const datePattern = /^(\d{4})-(\d{2})-(\d{2})$/;
const dateTimePattern = /^(\d{4}-\d{2}-\d{2})T\d{2}:\d{2}(:\d{2}(\.\d+)?)?([Zz]|[+-]\d{2}:\d{2})$/;

function isDate(value: string): boolean {
    const parts = datePattern.exec(value);
    if (!parts) {
        return false;
    }
    // A day that does not exist, such as 30 February, rolls over to another one.
    const date = new Date(`${value}T00:00:00Z`);
    return !Number.isNaN(date.getTime()) && date.toISOString().startsWith(value);
}

function isDateTime(value: string): boolean {
    const parts = dateTimePattern.exec(value);
    return parts !== null && isDate(parts[1] ?? '') && !Number.isNaN(Date.parse(value));
}

/** What is wrong with one value of a field. */
export function scalarError(field: SchemaField, value: unknown): string | undefined {
    if (value === undefined || value === null || value === '') {
        return text.value;
    }
    switch (field.kind) {
        case 'integer':
        case 'number':
            if (typeof value === 'number' && Number.isFinite(value)) {
                return undefined;
            }
            return typeof value === 'string' && jsonNumber.test(value) && !isExact(value)
                ? text.precision
                : text.number;
        case 'date':
            return typeof value === 'string' && isDate(value) ? undefined : text.date;
        case 'date-time':
            return typeof value === 'string' && isDateTime(value) ? undefined : text.dateTime;
        case 'enum':
            return typeof value === 'string' &&
                field.values.some((name) => name.toLowerCase() === value.toLowerCase())
                ? undefined
                : text.oneOf(field.values.join(', '));
        default:
            return typeof value === 'string' ? undefined : text.text;
    }
}

function order(field: SchemaField, value: unknown): number {
    return typeof value === 'number'
        ? value
        : Date.parse(field.kind === 'date' ? `${String(value)}T00:00:00Z` : String(value));
}

/** What stops a clause from being sent, in words. The engine checks everything again. */
export function valueError(
    field: SchemaField | undefined,
    operator: string,
    value: unknown,
): string | undefined {
    if (!field || !operatorsFor(field).includes(operator)) {
        return text.operator;
    }
    switch (arity(operator)) {
        case 'none':
            return undefined;
        case 'one':
            return scalarError(field, value);
        case 'list':
            if (!Array.isArray(value) || value.length === 0) {
                return text.list;
            }
            return value.map((item) => scalarError(field, item)).find(Boolean);
        case 'range': {
            if (!Array.isArray(value) || value.length !== 2) {
                return text.value;
            }
            const [from, to] = value as unknown[];
            return (
                scalarError(field, from) ??
                scalarError(field, to) ??
                (order(field, from) > order(field, to) ? text.range : undefined)
            );
        }
    }
}
