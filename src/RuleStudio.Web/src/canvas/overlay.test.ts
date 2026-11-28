import { describe, expect, it } from 'vitest';
import { example } from '@/test/graph';
import { logicKey, toOverlay } from './overlay';

describe('overlay', () => {
    it('maps the nodes of a test run by canvas node id', () => {
        const skipped = { nodeId: 'n-or', result: 'Skipped' };
        const decision = { nodeId: 'decision', result: 'NotSatisfied' };
        expect(
            toOverlay({
                decision: false,
                durationMs: 1,
                nodes: [decision, skipped, { nodeId: null, result: 'Satisfied' }],
            }),
        ).toEqual({ decision, 'n-or': skipped });
    });

    it('keeps its key when nodes only move, and changes it with the logic', () => {
        const moved = {
            ...example,
            nodes: example.nodes.map((node) => ({ ...node, position: { x: 5, y: 5 } })),
        };
        expect(logicKey(moved)).toBe(logicKey(example));
        expect(logicKey({ ...example, edges: example.edges.slice(1) })).not.toBe(logicKey(example));
    });
});
