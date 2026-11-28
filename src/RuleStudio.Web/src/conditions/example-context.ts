import { toScalar } from './clause-value';
import {
    asObject,
    isNullable,
    kindOf,
    resolve,
    type JsonObject,
    type SchemaField,
} from './schema-fields';

function exampleOf(document: unknown, node: unknown, seen: string[]): unknown {
    const refs: string[] = [];
    const schema = resolve(document, node, refs);
    const nothing = isNullable(node) || isNullable(schema) ? null : undefined;
    if (!schema || refs.some((ref) => seen.includes(ref))) {
        return nothing;
    }
    const given = Array.isArray(schema.examples)
        ? (schema.examples as unknown[])[0]
        : schema.default;
    if (given !== undefined && given !== null) {
        return structuredClone(given);
    }
    switch (kindOf(schema)) {
        case 'integer':
        case 'number':
            return 0;
        case 'string':
            return '';
        case 'enum':
            return (schema.enum as unknown[]).find((value) => value !== null);
        case 'date':
            return '2000-01-01';
        case 'date-time':
            return '2000-01-01T00:00:00Z';
        case 'boolean':
            return false;
        case 'object':
            return Object.fromEntries(
                Object.entries(asObject(schema.properties) ?? {})
                    .map(([name, property]) => [
                        name,
                        exampleOf(document, property, [...seen, ...refs]),
                    ])
                    .filter(([, value]) => value !== undefined),
            );
        default:
            return [schema.type].flat().includes('array') ? [] : nothing;
    }
}

/** A context that has every member of the schema, with the schema's examples or else plain values. */
export function exampleContext(jsonSchema: unknown): unknown {
    return exampleOf(jsonSchema, jsonSchema, []) ?? {};
}

function put(context: JsonObject, field: SchemaField, value: unknown): void {
    const segments = field.path.split('.');
    const last = segments.pop() ?? '';
    let parent = context;
    for (const segment of segments) {
        const child = asObject(parent[segment]) ?? {};
        parent[segment] = child;
        parent = child;
    }
    if (value === undefined) {
        Reflect.deleteProperty(parent, last);
    } else {
        parent[last] = value;
    }
}

/**
 * The context of a quick test (ruling R11): the engine binds the whole context schema, so the entered values are laid
 * over the example. An empty box means no value where the field may have none, and the example's value elsewhere.
 * An object has no value to enter: empty means none, any other text keeps the example's object.
 */
export function quickTestContext(
    jsonSchema: unknown,
    entries: readonly (readonly [SchemaField, string])[],
): unknown {
    const context = asObject(exampleContext(jsonSchema)) ?? {};
    // Objects first, so that a value entered inside one is not removed with it.
    const sorted = [...entries].sort(([a], [b]) => a.path.length - b.path.length);
    for (const [field, text] of sorted) {
        if (text !== '') {
            if (field.kind !== 'object') {
                put(
                    context,
                    field,
                    field.kind === 'boolean' ? text === 'true' : toScalar(field, text),
                );
            }
        } else if (field.empty !== 'never') {
            put(context, field, field.empty === 'null' ? null : undefined);
        }
    }
    return context;
}
