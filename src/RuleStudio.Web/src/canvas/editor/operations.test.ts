import { describe, expect, it } from 'vitest';
import { inputsByTarget } from '@/canvas/inputs';
import type { Graph } from '@/canvas/types';
import { condition, example, gate, graph, rule } from '@/test/graph';
import { newNodeId } from './ids';
import {
    addNode,
    connect,
    copy,
    disconnect,
    moveNodes,
    paste,
    removeNodes,
    reorderInput,
    setConditionVersion,
    setOperator,
    setOutput,
    setParameters,
} from './operations';

const ids = (of: Graph) => of.nodes.map((node) => node.id);
const node = (of: Graph, id: string) => of.nodes.find((known) => known.id === id);
const inputs = (of: Graph, id: string) =>
    (inputsByTarget(of).get(id) ?? []).map((edge) => [edge.source, edge.order]);
const edgeFrom = (of: Graph, source: string) => {
    const edge = of.edges.find((known) => known.source === source);
    if (!edge) {
        throw new Error(`No edge from ${source}.`);
    }
    return edge;
};

describe('newNodeId', () => {
    it('is n- and a short random part', () => {
        const made = new Set(Array.from({ length: 200 }, newNodeId));
        expect(made.size).toBe(200);
        for (const id of made) {
            expect(id).toMatch(/^n-[a-z0-9]{8}$/);
        }
    });
});

describe('addNode', () => {
    it('appends a node and leaves its input alone', () => {
        const before = graph([]);
        const after = addNode(before, rule('r', 'x'));
        expect(ids(after)).toEqual(['decision', 'r']);
        expect(ids(before)).toEqual(['decision']);
    });

    it('refuses a second decision and a used id', () => {
        const position = { x: 0, y: 0 };
        expect(addNode(example, { id: 'other', type: 'decision', position })).toBe(example);
        expect(addNode(example, gate('n-or', 'and'))).toBe(example);
    });
});

describe('removeNodes', () => {
    it('removes the nodes with their edges', () => {
        const after = removeNodes(example, ['n-or']);
        expect(ids(after)).not.toContain('n-or');
        expect(after.edges.map((edge) => edge.id)).toEqual(['e1', 'e2', 'e4', 'e7']);
    });

    it('never removes the decision', () => {
        expect(removeNodes(example, ['decision'])).toBe(example);
        const after = removeNodes(example, ['decision', 'n-and']);
        expect(ids(after)).toContain('decision');
        expect(ids(after)).not.toContain('n-and');
    });

    it('changes nothing for unknown ids', () => {
        expect(removeNodes(example, ['gone'])).toBe(example);
    });
});

describe('connect and disconnect', () => {
    const loose = graph([gate('a', 'and'), rule('r', 'x'), rule('s', 'y'), rule('t', 'z')]);

    it('numbers the inputs of a gate with the highest order and 10', () => {
        const two = connect(connect(loose, 'r', 'a'), 's', 'a');
        expect(inputs(two, 'a')).toEqual([
            ['r', 10],
            ['s', 20],
        ]);
        const gap = connect(disconnect(two, [edgeFrom(two, 'r').id]), 't', 'a');
        expect(inputs(gap, 'a')).toEqual([
            ['s', 20],
            ['t', 30],
        ]);
    });

    it('gives the edge into the decision no order, and every edge its own id', () => {
        const after = connect(connect(loose, 'r', 'a'), 'a', 'decision');
        expect(edgeFrom(after, 'a').order).toBeUndefined();
        expect(new Set(after.edges.map((edge) => edge.id)).size).toBe(2);
    });

    it('changes nothing when the connection is not allowed', () => {
        expect(connect(example, 'decision', 'n-and')).toBe(example);
        expect(connect(example, 'n-and', 'n-or')).toBe(example);
    });

    it('removes only the named edges', () => {
        expect(disconnect(example, ['e1', 'e7']).edges).toHaveLength(5);
        expect(disconnect(example, ['gone'])).toBe(example);
    });
});

describe('setOutput', () => {
    it('moves the output to the end of the new gate', () => {
        const after = setOutput(example, 'n-not', 'n-or');
        expect(after.edges.filter((edge) => edge.source === 'n-not')).toHaveLength(1);
        expect(inputs(after, 'n-or')).toEqual([
            ['n-country', 10],
            ['n-guarantor', 20],
            ['n-not', 30],
        ]);
    });

    it('removes the output with null', () => {
        const after = setOutput(example, 'n-not', null);
        expect(after.edges.map((edge) => edge.id)).not.toContain('e4');
        expect(after.edges).toHaveLength(6);
        expect(setOutput(after, 'n-not', null)).toBe(after);
    });

    it('keeps the edge and its order when the target stays', () => {
        expect(setOutput(example, 'n-adult', 'n-and')).toBe(example);
    });

    it('keeps the old output when the new target is not allowed', () => {
        expect(setOutput(example, 'n-and', 'n-or')).toBe(example);
        expect(setOutput(example, 'n-not', 'n-country')).toBe(example);
    });

    it('replaces the several outputs of an imported graph, also with one of them', () => {
        const twice = graph(
            [gate('a', 'and'), gate('b', 'or'), rule('r', 'x')],
            [
                ['r', 'a', 10],
                ['r', 'b', 10],
            ],
        );
        const after = setOutput(twice, 'r', 'a');
        expect(after.edges.map((edge) => [edge.source, edge.target])).toEqual([['r', 'a']]);
    });
});

describe('reorderInput', () => {
    const edge = (source: string) => edgeFrom(example, source).id;

    it('moves an input and rewrites the orders as 10, 20, 30', () => {
        const uneven = {
            ...example,
            edges: example.edges.map((e) => (e.id === 'e3' ? { ...e, order: 11 } : e)),
        };
        expect(inputs(reorderInput(uneven, 'n-and', edge('n-not'), -1), 'n-and')).toEqual([
            ['n-adult', 10],
            ['n-not', 20],
            ['n-or', 30],
        ]);
        expect(inputs(reorderInput(example, 'n-and', edge('n-adult'), 2), 'n-and')).toEqual([
            ['n-or', 10],
            ['n-not', 20],
            ['n-adult', 30],
        ]);
    });

    it('stops at the ends and changes nothing when the place stays', () => {
        expect(reorderInput(example, 'n-and', edge('n-adult'), -1)).toBe(example);
        expect(reorderInput(example, 'n-and', edge('n-not'), 5)).toBe(example);
        expect(reorderInput(example, 'n-and', edge('n-country'), 1)).toBe(example);
        expect(reorderInput(example, 'decision', edge('n-and'), 1)).toBe(example);
    });
});

describe('node settings', () => {
    it('switches a gate between and, or and xor, keeping the inputs', () => {
        const after = setOperator(example, 'n-and', 'xor');
        expect(node(after, 'n-and')?.operator).toBe('xor');
        expect(after.edges).toBe(example.edges);
    });

    it('does not switch from or to not, nor on a node that is no gate', () => {
        expect(setOperator(example, 'n-and', 'not')).toBe(example);
        expect(setOperator(example, 'n-not', 'and')).toBe(example);
        expect(setOperator(example, 'n-and', 'nand')).toBe(example);
        expect(setOperator(example, 'n-country', 'or')).toBe(example);
        expect(setOperator(example, 'n-and', 'and')).toBe(example);
    });

    it('sets the parameters of a code rule only', () => {
        const after = setParameters(example, 'n-country', { countries: ['FR'] });
        expect(node(after, 'n-country')?.parameters).toEqual({ countries: ['FR'] });
        const cleared = setParameters(after, 'n-country', undefined);
        expect(node(cleared, 'n-country')).not.toHaveProperty('parameters');
        expect(setParameters(example, 'n-and', {})).toBe(example);
        expect(setParameters(example, 'n-country', ['FR'])).toBe(example);
        const same = { countries: ['BE', 'LU', 'NL'] };
        expect(setParameters(example, 'n-country', same)).toBe(example);
    });

    it('sets the version of a condition only', () => {
        const after = setConditionVersion(example, 'n-adult', 3);
        expect(node(after, 'n-adult')?.condition).toEqual({
            id: 'applicant.is-adult',
            version: 3,
        });
        expect(setConditionVersion(example, 'n-adult', 2)).toBe(example);
        expect(setConditionVersion(example, 'n-adult', 0)).toBe(example);
        expect(setConditionVersion(example, 'n-adult', 1.5)).toBe(example);
        expect(setConditionVersion(example, 'n-or', 3)).toBe(example);
    });

    it('moves nodes, ignoring unknown ids and numbers that cannot be saved', () => {
        const after = moveNodes(example, { 'n-or': { x: 5, y: 6 }, gone: { x: 1, y: 1 } });
        expect(node(after, 'n-or')?.position).toEqual({ x: 5, y: 6 });
        expect(node(after, 'n-and')).toBe(node(example, 'n-and'));
        expect(moveNodes(example, { 'n-or': { x: 0, y: 0 } })).toBe(example);
        expect(moveNodes(example, { 'n-or': { x: Number.NaN, y: 0 } })).toBe(example);
    });
});

describe('copy and paste', () => {
    it('gives new ids and keeps the edges between the copied nodes with their order', () => {
        const clipboard = copy(example, ['n-or', 'n-country', 'n-guarantor']);
        expect(clipboard.edges.map((e) => e.id)).toEqual(['e5', 'e6']);
        const { graph: after, nodeIds } = paste(example, clipboard);
        expect(nodeIds).toHaveLength(3);
        expect(new Set(ids(after)).size).toBe(example.nodes.length + 3);
        expect(new Set(after.edges.map((e) => e.id)).size).toBe(example.edges.length + 2);
        const [or, country, guarantor] = nodeIds as [string, string, string];
        expect(inputs(after, or)).toEqual([
            [country, 10],
            [guarantor, 20],
        ]);
        // The edge from n-or to n-and left the selection, so the copy has no output.
        expect(after.edges.some((e) => e.source === or)).toBe(false);
        expect(node(after, country)).toMatchObject({
            rule: 'applicant.country-in',
            parameters: { countries: ['BE', 'LU', 'NL'] },
            position: { x: 40, y: 40 },
        });
    });

    it('never copies the decision', () => {
        const clipboard = copy(example, ['decision', 'n-and']);
        expect(clipboard.nodes.map((n) => n.id)).toEqual(['n-and']);
        expect(clipboard.edges).toEqual([]);
    });

    it('shares no objects with the graph, and an empty paste changes nothing', () => {
        const source = graph([condition('c', 'y')]);
        const pasted = paste(source, copy(source, ['c']));
        expect(pasted.graph.nodes[2]?.condition).not.toBe(source.nodes[1]?.condition);
        expect(paste(source, copy(source, [])).graph).toBe(source);
    });
});
