import {
    toErrorSchema,
    type ErrorTransformer,
    type RJSFSchema,
    type RJSFValidationError,
    type ValidatorType,
    type CustomValidator,
    type UiSchema,
} from '@rjsf/utils';
import { sameValue } from '@/canvas/editor/same';
import { strings } from '@/strings';

const text = strings.parameters.errors;

type Schema = Record<string, unknown>;

/** A problem, at the path of property names and list indexes that leads to the value. */
interface Problem {
    path: string[];
    keyword: string;
    message: string;
}

const isObject = (value: unknown): value is Schema =>
    typeof value === 'object' && value !== null && !Array.isArray(value);

const typeTests: Record<string, (value: unknown) => boolean> = {
    null: (value) => value === null,
    boolean: (value) => typeof value === 'boolean',
    string: (value) => typeof value === 'string',
    number: (value) => Number.isFinite(value),
    integer: (value) => Number.isInteger(value),
    array: Array.isArray,
    object: isObject,
};

/** The schema a local reference such as `#/properties/code` points at. */
function resolve(reference: string, root: unknown): unknown {
    return reference
        .slice(reference.indexOf('#') + 1)
        .split('/')
        .filter((part) => part !== '')
        .map((part) => part.replaceAll('~1', '/').replaceAll('~0', '~'))
        .reduce<unknown>((at, part) => (at as Schema | undefined)?.[part], root);
}

function matches(pattern: string, value: string): boolean {
    try {
        return new RegExp(pattern, 'u').test(value);
    } catch {
        // A .NET pattern JavaScript cannot read is left to the server.
        return true;
    }
}

function check(
    schema: unknown,
    value: unknown,
    root: unknown,
    path: string[],
    references: ReadonlySet<string> = new Set(),
): Problem[] {
    if (schema === false) {
        return [{ path, keyword: 'false', message: text.notAllowed }];
    }
    if (!isObject(schema)) {
        return [];
    }
    const found: Problem[] = [];
    const fail = (keyword: string, message: string, at = path) => {
        found.push({ path: at, keyword, message });
    };
    const same = (part: unknown, seen = references) => check(part, value, root, path, seen);
    const listOf = (part: unknown) => (Array.isArray(part) ? (part as unknown[]) : []);

    // A reference that leads back to itself without going deeper into the value would never end.
    if (typeof schema.$ref === 'string' && !references.has(schema.$ref)) {
        const seen = new Set([...references, schema.$ref]);
        found.push(...same(resolve(schema.$ref, root), seen));
    }
    for (const part of listOf(schema.allOf)) {
        found.push(...same(part));
    }
    const anyOf = listOf(schema.anyOf);
    if (anyOf.length > 0 && !anyOf.some((part) => same(part).length === 0)) {
        fail('anyOf', text.noOption);
    }
    const oneOf = listOf(schema.oneOf);
    if (oneOf.length > 0 && oneOf.filter((part) => same(part).length === 0).length !== 1) {
        fail('oneOf', text.noOption);
    }

    const types = [schema.type].flat().filter((type): type is string => typeof type === 'string');
    if (types.length > 0 && !types.some((type) => typeTests[type]?.(value) ?? true)) {
        fail('type', text.type(types.join(' / ')));
        return found;
    }
    if (Array.isArray(schema.enum) && !schema.enum.some((option) => sameValue(option, value))) {
        fail('enum', text.oneOf(schema.enum.map(String).join(', ')));
    }
    if (schema.const !== undefined && !sameValue(schema.const, value)) {
        fail('const', text.oneOf(JSON.stringify(schema.const)));
    }

    const limit = (keyword: string, broken: (n: number) => boolean, say: (n: number) => string) => {
        const bound = schema[keyword];
        if (typeof bound === 'number' && broken(bound)) {
            fail(keyword, say(bound));
        }
    };
    if (typeof value === 'number') {
        limit('minimum', (n) => value < n, text.minimum);
        limit('maximum', (n) => value > n, text.maximum);
        limit('exclusiveMinimum', (n) => value <= n, text.above);
        limit('exclusiveMaximum', (n) => value >= n, text.below);
    }
    if (typeof value === 'string') {
        // Counted in code points, as .NET and JSON Schema do.
        const { length } = Array.from(value);
        limit('minLength', (n) => length < n, text.minLength);
        limit('maxLength', (n) => length > n, text.maxLength);
        if (typeof schema.pattern === 'string' && !matches(schema.pattern, value)) {
            fail('pattern', text.pattern(schema.pattern));
        }
    }
    if (Array.isArray(value)) {
        limit('minItems', (n) => value.length < n, text.minItems);
        limit('maxItems', (n) => value.length > n, text.maxItems);
        if (isObject(schema.items)) {
            value.forEach((item, index) => {
                found.push(...check(schema.items, item, root, [...path, String(index)]));
            });
        }
    }
    if (isObject(value)) {
        const properties = isObject(schema.properties) ? schema.properties : {};
        for (const name of listOf(schema.required) as string[]) {
            if (value[name] === undefined) {
                fail('required', text.required, [...path, name]);
            }
        }
        for (const [name, item] of Object.entries(value)) {
            if (item === undefined) {
                continue;
            }
            const part = Object.hasOwn(properties, name)
                ? properties[name]
                : schema.additionalProperties;
            found.push(...check(part, item, root, [...path, name]));
        }
    }
    return found;
}

function toError({ path, keyword, message }: Problem): RJSFValidationError {
    const property = path.map((part) => `.${part}`).join('');
    return { name: keyword, message, property, stack: `${property} ${message}`.trim() };
}

function errorsOf(data: unknown, schema: unknown): RJSFValidationError[] {
    return check(schema, data, schema, []).map(toError);
}

/**
 * Validates the parameter forms. The usual rjsf validator (AJV) compiles every schema with `Function`, which the content
 * security policy of the host forbids, and the schemas are only known at run time, so they cannot be compiled when the
 * SPA is built. This one walks the schema instead. It knows the keywords a C# parameter record can export and ignores
 * the others (`format` among them): the engine checks the parameters again, and its answer is the one that counts.
 */
export const schemaValidator: ValidatorType = {
    validateFormData(
        formData: unknown,
        schema: RJSFSchema,
        _customValidate?: CustomValidator,
        transformErrors?: ErrorTransformer,
        uiSchema?: UiSchema,
    ) {
        const found = errorsOf(formData, schema);
        const errors = transformErrors ? transformErrors(found, uiSchema) : found;
        return { errors, errorSchema: toErrorSchema(errors) };
    },
    isValid: (schema, formData, rootSchema) => check(schema, formData, rootSchema, []).length === 0,
    // The interface of rjsf declares the type parameter.
    // eslint-disable-next-line @typescript-eslint/no-unnecessary-type-parameters
    rawValidation<Result>(schema: RJSFSchema, formData?: unknown) {
        return { errors: errorsOf(formData, schema) as Result[] };
    },
};
