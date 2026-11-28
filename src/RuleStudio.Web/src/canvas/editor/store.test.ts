import { describe, expect, it } from 'vitest';
import { example, gate, graph } from '@/test/graph';
import { createEditorStore, historyLimit, type EditorState } from './store';

function editor(initial = example) {
    const store = createEditorStore(initial);
    return () => store.getState();
}

const origin = { x: 0, y: 0 };
const position = (state: EditorState, id: string) =>
    state.graph.nodes.find((node) => node.id === id)?.position;

describe('editor store', () => {
    it('starts clean with nothing to undo', () => {
        const state = editor();
        expect(state()).toMatchObject({ dirty: false, past: [], future: [] });
        expect(state().graph).toBe(example);
    });

    it('records every operation as one entry that undo and redo follow', () => {
        const state = editor(graph([]));
        const add = (operator: string) =>
            state().addNode({ type: 'gate', operator, position: origin });
        const a = add('and');
        const b = add('or');
        const c = add('xor');
        state().connect(b, a);
        state().connect(c, a);
        state().reorderInput(a, state().graph.edges[1]?.id ?? '', -1);
        state().setOutput(a, 'decision');
        state().setOperator(a, 'or');
        state().disconnect([state().graph.edges[0]?.id ?? '']);
        state().removeNodes([c]);
        expect(state().past).toHaveLength(10);
        const end = state().graph;

        while (state().past.length > 0) {
            state().undo();
        }
        expect(state().graph.nodes.map((node) => node.id)).toEqual(['decision']);
        expect(state().dirty).toBe(false);
        while (state().future.length > 0) {
            state().redo();
        }
        expect(state().graph).toBe(end);
    });

    it('records parameters and condition versions', () => {
        const state = editor();
        state().setParameters('n-country', { countries: [] });
        state().setConditionVersion('n-adult', 3);
        expect(state().past).toHaveLength(2);
    });

    it('does nothing on undo or redo without history', () => {
        const state = editor();
        state().undo();
        state().redo();
        expect(state().graph).toBe(example);
    });

    it('records nothing for an operation that changes nothing', () => {
        const state = editor();
        state().connect('decision', 'n-and');
        state().removeNodes(['decision']);
        state().moveNodes({ 'n-or': origin });
        state().moveNodes({ 'n-or': origin }, true);
        state().moveNodes({});
        expect(state().past).toEqual([]);
        expect(state().dirty).toBe(false);
    });

    it('keeps 100 snapshots', () => {
        const state = editor();
        for (let x = 1; x <= 105; x++) {
            state().moveNodes({ 'n-or': { x, y: 0 } });
        }
        expect(historyLimit).toBe(100);
        expect(state().past).toHaveLength(100);
        for (let i = 0; i < 200; i++) {
            state().undo();
        }
        expect(position(state(), 'n-or')).toEqual({ x: 5, y: 0 });
        expect(state().future).toHaveLength(100);
    });

    it('clears redo on a new change, but not on a change of nothing or a selection', () => {
        const state = editor();
        state().setOperator('n-and', 'or');
        state().undo();
        state().select(['n-or']);
        state().moveNodes({ 'n-or': origin });
        expect(state().future).toHaveLength(1);
        state().setOperator('n-and', 'xor');
        expect(state().future).toEqual([]);
    });

    it('records a drag as one entry, showing it while it lasts', () => {
        const state = editor();
        state().moveNodes({ 'n-or': { x: 1, y: 1 } }, true);
        state().moveNodes({ 'n-or': { x: 2, y: 2 } }, true);
        expect(position(state(), 'n-or')).toEqual({ x: 2, y: 2 });
        expect(state()).toMatchObject({ dirty: true, past: [] });
        state().moveNodes({ 'n-or': { x: 3, y: 3 } });
        expect(state().past).toHaveLength(1);
        state().undo();
        expect(state().graph).toBe(example);
        state().redo();
        expect(position(state(), 'n-or')).toEqual({ x: 3, y: 3 });
    });

    it('records nothing for a drag that ends where it began', () => {
        const state = editor();
        state().setOperator('n-and', 'or');
        state().undo();
        state().moveNodes({ 'n-or': { x: 1, y: 1 } }, true);
        state().moveNodes({ 'n-or': origin });
        expect(state().graph).toBe(example);
        expect(state()).toMatchObject({ dirty: false, past: [] });
        expect(state().future).toHaveLength(1);
    });

    it('ends an unfinished drag before another operation or an undo', () => {
        const state = editor();
        state().moveNodes({ 'n-or': { x: 1, y: 1 } }, true);
        state().setOperator('n-and', 'or');
        expect(state().past).toHaveLength(2);

        state().moveNodes({ 'n-or': { x: 9, y: 9 } }, true);
        state().undo();
        expect(position(state(), 'n-or')).toEqual({ x: 1, y: 1 });
    });

    it('removes nodes and edges as one entry and drops them from the selection', () => {
        const state = editor();
        state().select(['n-or', 'n-not'], ['e2']);
        state().remove(state().selection.nodeIds, state().selection.edgeIds);
        expect(state().past).toHaveLength(1);
        expect(state().graph.nodes).toHaveLength(6);
        expect(state().graph.edges.map((edge) => edge.id)).toEqual(['e1']);
        expect(state().selection).toEqual({ nodeIds: [], edgeIds: [] });
    });

    it('keeps the selection out of the history', () => {
        const state = editor();
        state().setOperator('n-and', 'or');
        state().select(['n-or']);
        expect(state().past).toHaveLength(1);
        state().undo();
        expect(state().selection.nodeIds).toEqual(['n-or']);
        expect(state().dirty).toBe(false);
    });

    it('drops a node that undo takes away from the selection', () => {
        const state = editor();
        const id = state().addNode({ type: 'gate', operator: 'and', position: origin });
        state().select([id, 'n-or']);
        state().undo();
        expect(state().selection.nodeIds).toEqual(['n-or']);
    });

    it('pastes the copied nodes, selects them and offsets each further paste', () => {
        const state = editor();
        state().select(['n-blacklisted']);
        state().copy();
        // Copying nothing keeps what was copied before.
        state().select([]);
        state().copy();
        state().paste();
        const [first = ''] = state().selection.nodeIds;
        state().paste();
        const [second = ''] = state().selection.nodeIds;
        expect(first).not.toBe(second);
        expect(position(state(), first)).toEqual({ x: 40, y: 40 });
        expect(position(state(), second)).toEqual({ x: 80, y: 80 });
        expect(state().past).toHaveLength(2);
    });

    it('pastes nothing before a copy', () => {
        const state = editor();
        state().paste();
        expect(state().past).toEqual([]);
    });

    it('is dirty only while the graph differs from the saved one', () => {
        const state = editor();
        state().setOperator('n-and', 'or');
        expect(state().dirty).toBe(true);
        state().setOperator('n-and', 'and');
        expect(state().dirty).toBe(false);
    });

    it('measures dirty against what was sent when a save ends, keeping the history', () => {
        const state = editor();
        state().setOperator('n-and', 'or');
        const sent = state().graph;
        state().setOperator('n-and', 'xor');
        state().markSaved(sent);
        expect(state().dirty).toBe(true);
        state().undo();
        expect(state().dirty).toBe(false);
        state().undo();
        expect(state().dirty).toBe(true);
    });

    it('ignores the order of nodes, edges and members, and null for a member left out', () => {
        // As the host may return it: another order, and null where a member was left out.
        const stored = {
            ...example,
            nodes: [...example.nodes].reverse().map((node) => ({ operator: null, ...node })),
            edges: [...example.edges]
                .reverse()
                .map((edge) => ({ ...edge, order: edge.order ?? null })),
        };
        const state = editor();
        state().markSaved(stored);
        expect(state().dirty).toBe(false);
        state().markSaved(graph([gate('n-and', 'and')]));
        expect(state().dirty).toBe(true);
    });

    it('starts over with another graph, keeping the clipboard', () => {
        const state = editor();
        state().select(['n-or']);
        state().copy();
        state().setOperator('n-and', 'or');
        const other = graph([]);
        state().reset(other);
        expect(state()).toMatchObject({
            dirty: false,
            past: [],
            future: [],
            selection: { nodeIds: [], edgeIds: [] },
        });
        expect(state().graph).toBe(other);
        expect(state().clipboard?.nodes).toHaveLength(1);
    });
});
