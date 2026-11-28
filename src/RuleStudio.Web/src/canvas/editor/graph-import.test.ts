import { describe, expect, it } from 'vitest';
import { example, gate, graph } from '@/test/graph';
import { readImport } from './graph-import';

const read = (value: unknown) => readImport(JSON.stringify(value), 'loan-application');
const refused = (value: unknown) => () => read(value);
const crowd = Array.from({ length: 1000 }, (_, index) => gate(`g${String(index)}`, 'or'));

describe('importing a graph', () => {
    it('lays out a graph without positions and keeps positions that are there', () => {
        const imported = read(example).graph;
        expect(imported.nodes).toHaveLength(example.nodes.length);
        expect(imported.nodes.some((node) => node.position.x > 0)).toBe(true);
        expect(read(imported).graph).toEqual(imported);
    });

    it.each([
        ['text that is no JSON', () => readImport('{', 'loan-application')],
        ['neither format', refused({ nodes: 1 })],
        ['no decision', refused({ ...graph([]), nodes: [] })],
        ['two nodes with one id', refused(graph([gate('a', 'and'), gate('a', 'or')]))],
        ['an unknown operator', refused(graph([gate('a', 'nand')]))],
        ['an edge to a missing node', refused(graph([], [['x', 'decision']]))],
        ['a null node', refused({ ...graph([]), nodes: [null] })],
        ['too many nodes', refused(graph(crowd))],
        ['another schema version', refused({ ...graph([]), schemaVersion: 2 })],
    ])('refuses %s', (_, attempt) => {
        expect(attempt).toThrow();
    });
});

describe('importing a SPEC 1 definition', () => {
    const rule = (order?: number, id?: string) => ({
        kind: 'rule',
        rule: 'loan.has-guarantor',
        order,
        id,
    });
    const definition = (expression: unknown) => ({
        contextSchema: 'loan-application',
        expression,
    });

    it('builds the tree with inputs in run order and lays it out', () => {
        const { graph: built } = read(
            definition({ kind: 'and', id: 'top', children: [rule(5, 'late'), rule(1)] }),
        );
        expect(built.nodes.map((node) => node.type)).toEqual([
            'decision',
            'gate',
            'codeRule',
            'codeRule',
        ]);
        const inputs = built.edges.filter((edge) => edge.target === 'top');
        expect(inputs.map((edge) => edge.order)).toEqual([10, 20]);
        expect(inputs.at(-1)?.source).toBe('late');
        expect(built.evaluationMode).toBe('ShortCircuit');
        expect(built.nodes.some((node) => node.position.x > 0)).toBe(true);
    });

    it.each([
        ['an unknown kind', { kind: 'nand' }],
        ['an unknown member', { ...rule(), paramaters: {} }],
        ['children without an order', { kind: 'or', children: [rule(), rule(2)] }],
        ['two children with one order', { kind: 'or', children: [rule(1), rule(1)] }],
        ['two nodes with one id', { kind: 'or', children: [rule(1, 'a'), rule(2, 'a')] }],
        ['a node with the id of the decision', rule(undefined, 'decision')],
    ])('refuses %s', (_, expression) => {
        expect(refused(definition(expression))).toThrow();
    });

    it('refuses a definition of another context schema', () => {
        expect(refused({ contextSchema: 'order', expression: rule() })).toThrow(/order/);
    });
});
