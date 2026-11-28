import { arity } from './operators';
import type { SchemaField } from './schema-fields';

/** A value as typed: one text, or the texts of two bounds or of a list. */
export type RawValue = string | string[];

export const jsonNumber = /^-?(0|[1-9]\d*)(\.\d+)?([eE][+-]?\d+)?$/;

/** Whether a JavaScript number holds what was typed: it silently rounds long numbers. */
export function isExact(text: string): boolean {
    const mantissa = text.split(/[eE]/)[0] ?? '';
    const digits = mantissa.replace(/\D/g, '').replace(/^0+/, '').replace(/0+$/, '');
    return digits.length <= 15 && Number.isFinite(Number(text));
}

/** A typed text as the JSON value of its field. What is not a number stays a text, which is then refused. */
export function toScalar(field: SchemaField | undefined, text: string): unknown {
    const numeric = field?.kind === 'integer' || field?.kind === 'number';
    if (!numeric) {
        return text;
    }
    const trimmed = text.trim();
    return jsonNumber.test(trimmed) && isExact(trimmed) ? Number(trimmed) : trimmed;
}

/** The value of a clause, as the host takes it; undefined when the operator has none. */
export function toValue(field: SchemaField | undefined, operator: string, raw: RawValue): unknown {
    const texts = Array.isArray(raw) ? raw : [raw];
    switch (arity(operator)) {
        case 'none':
            return undefined;
        case 'range':
            return [toScalar(field, texts[0] ?? ''), toScalar(field, texts[1] ?? '')];
        case 'list':
            return texts.map((text) => toScalar(field, text));
        case 'one':
            return toScalar(field, texts[0] ?? '');
    }
}
