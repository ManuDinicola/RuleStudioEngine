import { describe, expect, it } from 'vitest';
import { example, gate, graph, rule } from '@/test/graph';
import { autoLayout, needsLayout, nodeSize } from './layout';
import type { Graph } from './types';

function box(laidOut: Graph, id: string) {
    const node = laidOut.nodes.find((known) => known.id === id);
    if (!node) {
        throw new Error(`No node ${id}.`);
    }
    const { width, height } = nodeSize(node);
    return { ...node.position, width, height, middle: node.position.y + height / 2 };
}

describe('needsLayout', () => {
    it('is true only when every position is (0,0)', () => {
        expect(needsLayout(example)).toBe(true);
        expect(needsLayout(autoLayout(example))).toBe(false);
    });
});

describe('autoLayout', () => {
    const laidOut = autoLayout(example);

    it('is deterministic, leaves its input alone and ignores old positions and edge order', () => {
        expect(autoLayout(example)).toEqual(laidOut);
        expect(autoLayout(laidOut)).toEqual(laidOut);
        const reversed = autoLayout({ ...example, edges: [...example.edges].reverse() });
        expect(reversed.nodes).toEqual(laidOut.nodes);
        expect(needsLayout(example)).toBe(true);
    });

    it('goes from left to right towards the decision', () => {
        for (const edge of laidOut.edges) {
            const source = box(laidOut, edge.source);
            expect(source.x + source.width).toBeLessThan(box(laidOut, edge.target).x);
        }
    });

    it('puts the inputs of a gate top to bottom in run order and centres the gate', () => {
        const middle = (id: string) => box(laidOut, id).middle;
        expect(middle('n-adult')).toBeLessThan(middle('n-or'));
        expect(middle('n-or')).toBeLessThan(middle('n-not'));
        expect(middle('n-country')).toBeLessThan(middle('n-guarantor'));
        expect(middle('n-or')).toBe((middle('n-country') + middle('n-guarantor')) / 2);
        expect(middle('decision')).toBe(middle('n-and'));
    });

    it('overlaps no two nodes', () => {
        const boxes = laidOut.nodes.map((node) => box(laidOut, node.id));
        boxes.forEach((a, index) => {
            for (const b of boxes.slice(index + 1)) {
                const apart =
                    a.x + a.width <= b.x ||
                    b.x + b.width <= a.x ||
                    a.y + a.height <= b.y ||
                    b.y + b.height <= a.y;
                expect(apart).toBe(true);
            }
        });
    });

    it('stacks detached nodes in a column on the far left', () => {
        const loose = autoLayout({
            ...example,
            nodes: [...example.nodes, rule('x', 'a.x'), gate('y', 'and')],
        });
        const others = loose.nodes.filter((node) => node.id !== 'x' && node.id !== 'y');
        expect(box(loose, 'x').x + box(loose, 'x').width).toBeLessThan(
            Math.min(...others.map((node) => node.position.x)),
        );
        expect(box(loose, 'y').middle).toBeGreaterThan(box(loose, 'x').middle);
    });

    it('ends on a cycle', () => {
        const cycle = graph(
            [gate('a', 'not'), gate('b', 'not')],
            [
                ['a', 'decision'],
                ['b', 'a'],
                ['a', 'b'],
            ],
        );
        expect(needsLayout(autoLayout(cycle))).toBe(false);
    });
});
