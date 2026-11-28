import type { RJSFSchema } from '@rjsf/utils';
import { describe, expect, it, vi } from 'vitest';
import { schemaValidator } from './schema-validator';

const schema: RJSFSchema = {
    type: 'object',
    properties: {
        countries: { type: 'array', items: { type: 'string', minLength: 2 }, minItems: 1 },
        minimum: { type: ['integer', 'null'], minimum: 0, maximum: 10 },
        kind: { enum: ['a', 'b'] },
        code: { type: 'string', pattern: '^[A-Z]+$' },
        other: { $ref: '#/properties/code' },
        either: { anyOf: [{ type: 'string' }, { type: 'boolean' }] },
    },
    required: ['countries'],
};

const problems = (data: unknown) =>
    schemaValidator.validateFormData(data, schema).errors.map((error) => error.property);

describe('schema validator', () => {
    it('accepts data that fits', () => {
        const data = {
            countries: ['BE'],
            minimum: null,
            kind: 'a',
            code: 'AB',
            other: 'C',
            either: true,
        };
        expect(problems(data)).toEqual([]);
        expect(schemaValidator.isValid(schema, data, schema)).toBe(true);
    });

    it('names the field of every problem', () => {
        expect(problems({})).toEqual(['.countries']);
        expect(problems({ countries: [] })).toEqual(['.countries']);
        expect(
            problems({
                countries: ['B'],
                minimum: 1.5,
                kind: 'c',
                code: 'ab',
                other: 'c',
                either: 1,
            }),
        ).toEqual(['.countries.0', '.minimum', '.kind', '.code', '.other', '.either']);
        expect(problems({ countries: ['BE'], minimum: 11 })).toEqual(['.minimum']);
        expect(schemaValidator.isValid(schema, {}, schema)).toBe(false);
    });

    it('puts the messages where the form looks for them', () => {
        const { errorSchema } = schemaValidator.validateFormData({}, schema);
        expect(errorSchema).toHaveProperty('countries.__errors', ['This value is required.']);
    });

    it('never compiles code, which the content security policy of the host forbids', () => {
        const compile = vi.spyOn(globalThis, 'Function');
        schemaValidator.validateFormData({ countries: ['BE'] }, schema);
        expect(compile).not.toHaveBeenCalled();
    });
});
