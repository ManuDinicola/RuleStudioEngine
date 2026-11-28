import { describe, expect, it } from 'vitest';
import { condition, example, gate, graph, rule } from '@/test/graph';
import { canConnect, canSetOutput } from './rules';

const nodes = [
    gate('a', 'and'),
    gate('b', 'or'),
    gate('n', 'not'),
    rule('r', 'x'),
    condition('c', 'y'),
];
const loose = graph(nodes);

describe('canConnect', () => {
    it('accepts a free output into a gate or into the empty decision', () => {
        expect(canConnect(loose, 'r', 'a')).toBe(true);
        expect(canConnect(loose, 'c', 'n')).toBe(true);
        expect(canConnect(loose, 'a', 'decision')).toBe(true);
        expect(canConnect(loose, 'r', 'decision')).toBe(true);
    });

    it('rejects a missing node and a node connected to itself', () => {
        expect(canConnect(loose, 'gone', 'a')).toBe(false);
        expect(canConnect(loose, 'r', 'gone')).toBe(false);
        expect(canConnect(loose, 'a', 'a')).toBe(false);
    });

    it('rejects an edge into a rule or a condition, and one out of the decision', () => {
        expect(canConnect(loose, 'a', 'r')).toBe(false);
        expect(canConnect(loose, 'a', 'c')).toBe(false);
        expect(canConnect(loose, 'decision', 'a')).toBe(false);
    });

    it('allows one output per node', () => {
        const wired = graph(nodes, [['r', 'a']]);
        expect(canConnect(wired, 'r', 'b')).toBe(false);
        expect(canConnect(wired, 'r', 'a')).toBe(false);
    });

    it('allows one input on NOT and on the decision, and any number on the other gates', () => {
        const wired = graph(nodes, [
            ['r', 'n'],
            ['b', 'decision'],
            ['c', 'a'],
        ]);
        expect(canConnect(wired, 'a', 'n')).toBe(false);
        expect(canConnect(wired, 'a', 'decision')).toBe(false);
        expect(canConnect(wired, 'n', 'a')).toBe(true);
    });

    it('rejects a cycle, direct or through other gates', () => {
        const chain = graph(
            [gate('a', 'and'), gate('b', 'or'), gate('c', 'xor')],
            [
                ['a', 'b'],
                ['b', 'c'],
            ],
        );
        expect(canConnect(chain, 'b', 'a')).toBe(false);
        expect(canConnect(chain, 'c', 'a')).toBe(false);
    });

    it('ends on a graph that already has a cycle', () => {
        const cycle = graph(
            [gate('a', 'and'), gate('b', 'or'), gate('c', 'xor')],
            [
                ['a', 'b'],
                ['b', 'a'],
            ],
        );
        expect(canConnect(cycle, 'c', 'a')).toBe(true);
    });

    it('does not count an edge to or from a missing node, which is not drawn', () => {
        const dangling = graph(nodes, [
            ['r', 'gone'],
            ['gone', 'n'],
        ]);
        expect(canConnect(dangling, 'r', 'n')).toBe(true);
    });
});

describe('canSetOutput', () => {
    it('judges the target as if the node had no output yet', () => {
        expect(canSetOutput(example, 'n-not', 'decision')).toBe(false);
        expect(canSetOutput(example, 'n-not', 'n-or')).toBe(true);
        expect(canSetOutput(example, 'n-not', 'n-and')).toBe(true);
        expect(canSetOutput(example, 'n-and', 'n-or')).toBe(false);
    });
});
