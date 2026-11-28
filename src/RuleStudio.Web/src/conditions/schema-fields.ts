export type FieldKind =
    'integer' | 'number' | 'string' | 'enum' | 'date' | 'date-time' | 'boolean' | 'object';

/** A field of a context schema that a condition can see. */
export interface SchemaField {
    /** The name inside its object. */
    name: string;
    /** The dot path, as a clause names the field. */
    path: string;
    /** `object` is a branch of the tree; only the null checks apply to it. */
    kind: FieldKind;
    /** The field, or an object above it, is nullable or optional. */
    nullable: boolean;
    /** What the context can say when there is no value: `null`, or leaving the member out; else it needs a value. */
    empty: 'null' | 'omit' | 'never';
    /** The names of an enum; empty for other kinds. */
    values: string[];
    children: SchemaField[];
}

export type JsonObject = Record<string, unknown>;

// The engine takes paths of 32 segments; a picker that deep is no use, and recursive types would grow without end.
const maxDepth = 8;

export function asObject(value: unknown): JsonObject | undefined {
    return typeof value === 'object' && value !== null && !Array.isArray(value)
        ? (value as JsonObject)
        : undefined;
}

/** Follows `$ref` pointers into the same document; `refs` collects the pointers followed. */
export function resolve(
    document: unknown,
    node: unknown,
    refs: string[] = [],
): JsonObject | undefined {
    let current = asObject(node);
    while (typeof current?.$ref === 'string') {
        const pointer = current.$ref;
        if (!pointer.startsWith('#') || refs.includes(pointer) || refs.length > 64) {
            return undefined;
        }
        refs.push(pointer);
        let target: unknown = document;
        for (const token of pointer.slice(1).split('/').slice(1)) {
            const name = token.replaceAll('~1', '/').replaceAll('~0', '~');
            target = (target as JsonObject | undefined)?.[name];
        }
        current = asObject(target);
    }
    return current;
}

function types(node: JsonObject): unknown[] {
    return Array.isArray(node.type) ? (node.type as unknown[]) : [node.type];
}

export function isNullable(node: unknown): boolean {
    return types(asObject(node) ?? {}).includes('null');
}

/** The kind of a schema node, as the engine reads it; undefined for arrays and types a condition cannot use. */
export function kindOf(node: JsonObject): FieldKind | undefined {
    const names = types(node).filter((name) => name !== 'null');
    if (names.length !== 1) {
        return undefined;
    }
    switch (names[0]) {
        case 'string':
            if (Array.isArray(node.enum)) {
                return 'enum';
            }
            return node.format === 'date' || node.format === 'date-time' ? node.format : 'string';
        case 'integer':
        case 'number':
        case 'boolean':
            return names[0];
        case 'object':
            return asObject(node.properties) ? 'object' : undefined;
        default:
            return undefined;
    }
}

/** The fields of an exported context schema, as a tree. */
export function schemaFields(jsonSchema: unknown): SchemaField[] {
    function fieldsOf(
        parent: JsonObject,
        prefix: string,
        above: boolean,
        seen: string[],
        depth: number,
    ): SchemaField[] {
        const required = Array.isArray(parent.required) ? (parent.required as unknown[]) : [];
        return Object.entries(asObject(parent.properties) ?? {}).flatMap(([name, property]) => {
            const refs: string[] = [];
            const node = resolve(jsonSchema, property, refs);
            const kind = node && kindOf(node);
            // A reference met again on the way down is a recursive type: it is listed once.
            if (!node || !kind || refs.some((ref) => seen.includes(ref))) {
                return [];
            }
            const canBeNull = isNullable(property) || isNullable(node);
            const optional = !required.includes(name);
            const nullable = above || canBeNull || optional;
            const path = prefix + name;
            const children =
                kind === 'object' && depth < maxDepth
                    ? fieldsOf(node, `${path}.`, nullable, [...seen, ...refs], depth + 1)
                    : [];
            const field: SchemaField = {
                name,
                path,
                kind,
                nullable,
                empty: canBeNull ? 'null' : optional ? 'omit' : 'never',
                values:
                    kind === 'enum'
                        ? (node.enum as unknown[]).filter((value) => typeof value === 'string')
                        : [],
                children,
            };
            return [field];
        });
    }

    const root = resolve(jsonSchema, jsonSchema);
    return root ? fieldsOf(root, '', false, [], 1) : [];
}

/** Every field of the tree, each object before its fields. */
export function flatFields(fields: readonly SchemaField[]): SchemaField[] {
    return fields.flatMap((field) => [field, ...flatFields(field.children)]);
}

/** The field of a dot path. As in the engine, the case of a name does not matter. */
export function findField(fields: readonly SchemaField[], path: string): SchemaField | undefined {
    const all = flatFields(fields);
    return (
        all.find((field) => field.path === path) ??
        all.find((field) => field.path.toLowerCase() === path.toLowerCase())
    );
}
