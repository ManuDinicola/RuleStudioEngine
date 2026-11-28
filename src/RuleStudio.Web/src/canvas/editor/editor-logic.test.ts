import { describe, expect, it } from 'vitest';
import { gate, graph, rule } from '@/test/graph';
import { invalidTargets } from './decorate';
import { freePosition } from './placement';

describe('invalid targets while a line is drawn', () => {
    const drawn = graph(
        [gate('a', 'and'), gate('n', 'not'), rule('r', 'x'), rule('s', 'y')],
        [
            ['a', 'decision'],
            ['s', 'n', 10],
        ],
    );

    it('greys what the line may not end at', () => {
        expect(invalidTargets(drawn, { nodeId: 'r', handleType: 'source' })).toEqual(
            new Set(['decision', 'n', 's']),
        );
    });

    it('works from an input too', () => {
        expect(invalidTargets(drawn, { nodeId: 'a', handleType: 'target' })).toEqual(
            new Set(['decision', 's']),
        );
    });
});

describe('free position', () => {
    it('moves a new node below the ones it would cover', () => {
        const node = { type: 'gate', operator: 'or' };
        const empty = { ...graph([]), nodes: [] };
        const first = freePosition(empty, node, { x: 100, y: 100 });
        const taken = { ...empty, nodes: [{ ...node, id: 'a', position: first }] };
        const second = freePosition(taken, node, { x: 100, y: 100 });
        expect(second.x).toBe(first.x);
        expect(second.y).toBeGreaterThanOrEqual(first.y + 44);
    });
});
