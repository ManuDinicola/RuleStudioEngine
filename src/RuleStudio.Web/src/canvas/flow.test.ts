import { describe, expect, it } from 'vitest';
import { catalog, example } from '@/test/graph';
import { toFlow } from './flow';

describe('toFlow', () => {
    it('ranks the inputs of a gate 1, 2, 3 and leaves the edge into the decision bare', () => {
        const { edges } = toFlow(example, catalog, 'Loan');
        expect(Object.fromEntries(edges.map((edge) => [edge.id, edge.data?.rank]))).toEqual({
            e1: undefined,
            e2: 1,
            e3: 2,
            e4: 3,
            e5: 1,
            e6: 2,
            e7: 1,
        });
    });

    it('leaves out edges to missing nodes', () => {
        const broken = { ...example, edges: [{ id: 'x', source: 'gone', target: 'decision' }] };
        expect(toFlow(broken, catalog, 'Loan').edges).toEqual([]);
    });
});
