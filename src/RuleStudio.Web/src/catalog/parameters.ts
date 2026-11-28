import { strings } from '@/strings';

export interface Parameter {
    name: string;
    type: string;
    required: boolean;
}

type JsonSchema = Record<string, unknown>;

function asObject(value: unknown): JsonSchema {
    return typeof value === 'object' && value !== null ? (value as JsonSchema) : {};
}

/** The names of a parameter schema, in the order the C# record declares them. */
export function parameterNames(schema: unknown): string[] {
    return Object.keys(asObject(asObject(schema).properties));
}

/** The parameters a parameter schema declares, in words. */
export function parametersIn(schema: unknown): Parameter[] {
    const { properties, required } = asObject(schema);
    const needed = Array.isArray(required) ? (required as unknown[]) : [];
    return Object.entries(asObject(properties)).map(([name, property]) => ({
        name,
        type: typeName(property),
        required: needed.includes(name),
    }));
}

function typeName(schema: unknown): string {
    const { type, items, format, enum: values } = asObject(schema);
    if (Array.isArray(values)) {
        return strings.codeRules.oneOf(values.map(String).join(', '));
    }
    const names = (Array.isArray(type) ? (type as unknown[]) : [type]).filter(
        (name): name is string => typeof name === 'string' && name !== 'null',
    );
    const name = names[0] ?? strings.codeRules.anyType;
    if (name === 'array') {
        return strings.codeRules.listOf(typeName(items));
    }
    return typeof format === 'string' ? `${name} (${format})` : name;
}
