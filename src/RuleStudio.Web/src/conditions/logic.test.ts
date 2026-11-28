import { describe, expect, it } from 'vitest';
import { loanSchema } from '@/test/conditions';
import { toValue } from './clause-value';
import { exampleContext, quickTestContext } from './example-context';
import { operatorsFor } from './operators';
import { findField, flatFields, schemaFields } from './schema-fields';
import { clauseSentence } from './sentence';
import { valueError } from './value-error';

const fields = schemaFields(loanSchema);

function field(path: string) {
    const found = findField(fields, path);
    if (!found) {
        throw new Error(`No field ${path}.`);
    }
    return found;
}

describe('schema fields', () => {
    it('lists the tree with kinds, without arrays and unsupported types, and ends recursion', () => {
        const listed = flatFields(fields).map((f) => [f.path, f.kind, f.nullable]);
        expect(listed).toEqual([
            ['applicant', 'object', false],
            ['applicant.age', 'integer', false],
            ['applicant.countryCode', 'string', false],
            ['applicant.isBlacklisted', 'boolean', true],
            ['applicant.nickname', 'string', true],
            ['applicant.birthDate', 'date', false],
            ['applicant.level', 'enum', false],
            ['applicant.seenAt', 'date-time', false],
            ['amount', 'number', false],
            ['guarantor', 'object', true],
            ['guarantor.name', 'string', true],
            // The recursion is followed once, then ends.
            ['guarantor.partner', 'object', true],
            ['guarantor.partner.name', 'string', true],
        ]);
        expect(field('Applicant.AGE').path).toBe('applicant.age');
        expect(schemaFields(null)).toEqual([]);
    });

    it('offers the operators of the kind, and the null checks only for a nullable field', () => {
        const operators = (path: string) => operatorsFor(field(path)).join(' ');
        expect(operators('applicant.age')).toBe('eq neq lt lte gt gte between in notIn');
        expect(operators('applicant.nickname')).toBe(
            'eq neq startsWith endsWith contains in notIn isNull isNotNull',
        );
        expect(operators('applicant.level')).toBe('eq neq in notIn');
        expect(operators('applicant.birthDate')).toBe('before after onOrBefore onOrAfter between');
        expect(operators('applicant.isBlacklisted')).toBe('isTrue isFalse isNull isNotNull');
        expect(operators('guarantor')).toBe('isNull isNotNull');
        // An object that is never null cannot be used.
        expect(operators('applicant')).toBe('');
    });
});

describe('clause values', () => {
    const check = (path: string, operator: string, raw: string | string[]) =>
        valueError(field(path), operator, toValue(field(path), operator, raw));

    it.each<[string, string, string | string[]]>([
        ['applicant.age', 'gte', '18'],
        ['amount', 'eq', '-1.5e3'],
        ['applicant.age', 'between', ['18', '18']],
        ['applicant.age', 'in', ['1', '2']],
        ['applicant.countryCode', 'eq', 'abc'],
        ['applicant.level', 'eq', 'gold'],
        ['applicant.birthDate', 'before', '2024-02-29'],
        ['applicant.seenAt', 'between', ['2026-01-01T10:00:00+02:00', '2026-01-01T09:00:00Z']],
        ['applicant.isBlacklisted', 'isTrue', ''],
        ['guarantor', 'isNull', ''],
    ])('accepts %s %s %j', (path, operator, raw) => {
        expect(check(path, operator, raw)).toBeUndefined();
    });

    it.each<[string, string, string | string[]]>([
        ['applicant.age', 'gte', 'abc'],
        ['applicant.age', 'gte', ''],
        ['applicant.age', 'gte', '0x10'],
        ['amount', 'eq', '1e999'],
        ['amount', 'eq', '12345678901234567890'],
        ['applicant.age', 'between', ['19', '18']],
        ['applicant.age', 'between', ['18', '']],
        ['applicant.age', 'in', []],
        ['applicant.age', 'in', ['1', 'x']],
        ['applicant.countryCode', 'eq', ''],
        ['applicant.countryCode', 'gte', 'a'],
        ['applicant.level', 'eq', 'Silver'],
        ['applicant.birthDate', 'before', '2026-02-29'],
        ['applicant.seenAt', 'before', '2026-01-01T10:00:00'],
        ['applicant.seenAt', 'between', ['2026-01-01T10:00:00Z', '2026-01-01T10:00:00+02:00']],
    ])('refuses %s %s %j', (path, operator, raw) => {
        expect(check(path, operator, raw)).toEqual(expect.any(String));
    });

    it('sends numbers as numbers and nothing for the operators without a value', () => {
        expect(toValue(field('applicant.age'), 'in', ['1', '2.5'])).toEqual([1, 2.5]);
        expect(toValue(field('applicant.isBlacklisted'), 'isTrue', '')).toBeUndefined();
    });
});

describe('sentence and example', () => {
    it('writes a clause as a sentence', () => {
        expect(clauseSentence({ field: 'applicant.age', operator: 'gte', value: 18 })).toBe(
            'applicant.age >= 18',
        );
        expect(clauseSentence({ field: 'a', operator: 'between', value: [1, 2] })).toBe(
            'a between 1 and 2',
        );
        expect(clauseSentence({ field: 'a', operator: 'isNull' })).toBe('a is empty');
    });

    it('builds a whole example context', () => {
        expect(exampleContext(loanSchema)).toEqual({
            applicant: {
                age: 0,
                countryCode: '',
                isBlacklisted: false,
                nickname: '',
                birthDate: '2000-01-01',
                level: 'Basic',
                seenAt: '2000-01-01T00:00:00Z',
                tags: [],
            },
            amount: 0,
            guarantor: { name: '', partner: { name: '', partner: null } },
        });
    });

    it('lays the entered values over the example; empty means no value where one may be missing', () => {
        const context = quickTestContext(loanSchema, [
            [field('applicant.age'), '16'],
            [field('amount'), ''],
            [field('applicant.nickname'), ''],
            [field('applicant.isBlacklisted'), ''],
            [field('guarantor.name'), 'Ann'],
        ]) as { applicant: Record<string, unknown>; amount: unknown; guarantor: unknown };
        expect(context.applicant.age).toBe(16);
        expect(context.amount).toBe(0);
        expect(context.applicant.nickname).toBeNull();
        expect(context.applicant).not.toHaveProperty('isBlacklisted');
        expect(context.guarantor).toMatchObject({ name: 'Ann' });
        expect(quickTestContext(loanSchema, [[field('guarantor'), '']])).toMatchObject({
            guarantor: null,
        });
    });
});
