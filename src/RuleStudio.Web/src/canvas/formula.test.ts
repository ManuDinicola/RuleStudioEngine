import { describe, expect, it } from 'vitest';
import { catalog, codeRules, condition, example, gate, graph, rule } from '@/test/graph';
import { toFormula } from './formula';

describe('toFormula', () => {
    it('writes the example of the specification', () => {
        expect(toFormula(example, catalog)).toBe(
            'applicant.is-adult AND (country-in(BE, LU, NL) OR has-guarantor) AND NOT is-blacklisted',
        );
    });

    it('shows a missing input as ?', () => {
        const alone = (operator: string) =>
            toFormula(graph([gate('g', operator)], [['g', 'decision']]), catalog);
        expect(toFormula(graph([]), catalog)).toBe('?');
        expect(alone('and')).toBe('? AND ?');
        expect(alone('not')).toBe('NOT ?');
        const one = graph(
            [gate('g', 'or'), rule('r', 'loan.has-guarantor')],
            [
                ['g', 'decision'],
                ['r', 'g', 10],
            ],
        );
        expect(toFormula(one, catalog)).toBe('has-guarantor OR ?');
    });

    it('parenthesises a gate inside another operator, also inside NOT', () => {
        const nested = graph(
            [
                gate('not', 'not'),
                gate('xor', 'xor'),
                gate('and', 'and'),
                condition('a', 'a'),
                condition('b', 'b'),
                condition('c', 'c'),
            ],
            [
                ['not', 'decision'],
                ['xor', 'not'],
                ['and', 'xor', 20],
                ['a', 'xor', 10],
                ['b', 'and', 10],
                ['c', 'and', 20],
            ],
        );
        expect(toFormula(nested, catalog)).toBe('NOT (a XOR (b AND c))');
    });

    it('orders parameter values as the schema of the rule does', () => {
        const two = {
            ...catalog,
            codeRules: [
                {
                    ...codeRules[0],
                    id: 'x.between',
                    parameterSchema: { properties: { min: {}, max: {} } },
                },
            ],
        };
        const one = graph([rule('r', 'x.between', { max: 9, min: 1 })], [['r', 'decision']]);
        expect(toFormula(one, two)).toBe('between(1, 9)');
    });

    it('ends on a cycle and on an edge from a missing node', () => {
        const cycle = graph(
            [gate('a', 'not'), gate('b', 'not')],
            [
                ['a', 'decision'],
                ['b', 'a'],
                ['a', 'b'],
            ],
        );
        expect(toFormula(cycle, catalog)).toBe('NOT NOT ?');
        expect(toFormula(graph([], [['gone', 'decision']]), catalog)).toBe('?');
    });
});
