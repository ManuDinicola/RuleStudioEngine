import { createStore, type StoreApi } from 'zustand/vanilla';
import type { Graph, GraphNode } from '@/canvas/types';
import { record, redo, undo, type History } from './history';
import { newNodeId } from './ids';
import * as operations from './operations';
import type { Clipboard, Positions } from './operations';
import { sameGraph } from './same';

export { historyLimit } from './history';

export interface Selection {
    nodeIds: string[];
    edgeIds: string[];
}

export interface EditorState extends History {
    /** The graph as it was before the drag that is going on, if one is. */
    dragStart: Graph | null;
    /** The graph as it was last saved. */
    saved: Graph;
    /** Whether `graph` says something else than `saved`. */
    dirty: boolean;
    /** Not part of the history. */
    selection: Selection;
    clipboard: Clipboard | null;

    /** Adds a node under a new id, which is returned. */
    addNode(node: Omit<GraphNode, 'id'>): string;
    removeNodes(nodeIds: readonly string[]): void;
    /** Replaces the whole graph, such as by an import, as one step to undo. */
    replace(graph: Graph): void;
    /** Removes nodes and edges as one change: what the Delete key does. */
    remove(nodeIds: readonly string[], edgeIds: readonly string[]): void;
    connect(source: string, target: string): void;
    disconnect(edgeIds: readonly string[]): void;
    setOutput(nodeId: string, targetId: string | null): void;
    reorderInput(gateId: string, edgeId: string, delta: number): void;
    setOperator(nodeId: string, operator: string): void;
    /**
     * `field` names the form field a value is typed in: further calls for the same field, with nothing in between, are
     * the same step to undo.
     */
    setParameters(nodeId: string, parameters: unknown, field?: string): void;
    setConditionVersion(nodeId: string, version: number): void;
    /**
     * While `dragging`, the graph follows without a history entry. The call without it ends the drag, and the whole
     * drag is one entry. Any other change, and undo and redo, end a drag too.
     */
    moveNodes(positions: Positions, dragging?: boolean): void;
    select(nodeIds: readonly string[], edgeIds?: readonly string[]): void;
    /** Copies the selected nodes. With none selected, the clipboard stays as it was. */
    copy(): void;
    /** Pastes and selects the pasted nodes. Pasting again puts the next copy further on. */
    paste(): void;
    undo(): void;
    redo(): void;
    /** Call when a save succeeded, with the graph that was sent: later changes stay unsaved. */
    markSaved(graph: Graph): void;
    /** Starts over with another saved graph, such as a reloaded draft, without history or selection. */
    reset(graph: Graph): void;
}

export type EditorStore = StoreApi<EditorState>;

const nothing: Selection = { nodeIds: [], edgeIds: [] };

/** The history with a drag that is still going on ended: one entry, or none if all is where it was. */
function settle({ past, graph, future, dragStart }: History & { dragStart: Graph | null }) {
    const history: History = { past, graph, future };
    if (!dragStart) {
        return history;
    }
    const before = { past, graph: dragStart, future };
    return sameGraph(dragStart, graph) ? before : record(before, graph);
}

/** The selection without what the graph no longer has. */
function within(selection: Selection, graph: Graph): Selection {
    const kept = (ids: string[], items: { id: string }[]) => {
        const known = new Set(items.map((item) => item.id));
        return ids.filter((id) => known.has(id));
    };
    const nodeIds = kept(selection.nodeIds, graph.nodes);
    const edgeIds = kept(selection.edgeIds, graph.edges);
    return nodeIds.length === selection.nodeIds.length &&
        edgeIds.length === selection.edgeIds.length
        ? selection
        : { nodeIds, edgeIds };
}

/** The state of one editor. Components read it with zustand's `useStore(store, selector)`. */
export function createEditorStore(initial: Graph): EditorStore {
    return createStore<EditorState>()((set, get) => {
        /** The node and field whose typing the last history entry holds, while further typing may join it. */
        let typing: string | null = null;

        function show(history: History, selection = get().selection) {
            typing = null;
            set({
                ...history,
                dragStart: null,
                dirty: !sameGraph(history.graph, get().saved),
                selection: within(selection, history.graph),
            });
        }

        function change(operation: (graph: Graph) => Graph) {
            const history = settle(get());
            show(record(history, operation(history.graph)));
        }

        return {
            past: [],
            graph: initial,
            future: [],
            dragStart: null,
            saved: initial,
            dirty: false,
            selection: nothing,
            clipboard: null,

            addNode(node) {
                const id = newNodeId();
                change((graph) => operations.addNode(graph, { ...node, id }));
                return id;
            },
            removeNodes: (nodeIds) => {
                change((graph) => operations.removeNodes(graph, nodeIds));
            },
            replace: (replacement) => {
                change((graph) => (sameGraph(graph, replacement) ? graph : replacement));
            },
            remove: (nodeIds, edgeIds) => {
                change((graph) =>
                    operations.removeNodes(operations.disconnect(graph, edgeIds), nodeIds),
                );
            },
            connect: (source, target) => {
                change((graph) => operations.connect(graph, source, target));
            },
            disconnect: (edgeIds) => {
                change((graph) => operations.disconnect(graph, edgeIds));
            },
            setOutput: (nodeId, targetId) => {
                change((graph) => operations.setOutput(graph, nodeId, targetId));
            },
            reorderInput: (gateId, edgeId, delta) => {
                change((graph) => operations.reorderInput(graph, gateId, edgeId, delta));
            },
            setOperator: (nodeId, operator) => {
                change((graph) => operations.setOperator(graph, nodeId, operator));
            },
            setParameters(nodeId, parameters, field) {
                const key = field === undefined ? null : `${nodeId}:${field}`;
                const before = get().graph;
                if (key !== null && key === typing) {
                    const graph = operations.setParameters(before, nodeId, parameters);
                    set({ graph, dirty: !sameGraph(graph, get().saved) });
                    return;
                }
                change((graph) => operations.setParameters(graph, nodeId, parameters));
                if (get().graph !== before) {
                    typing = key;
                }
            },
            setConditionVersion: (nodeId, version) => {
                change((graph) => operations.setConditionVersion(graph, nodeId, version));
            },

            moveNodes(positions, dragging = false) {
                const state = get();
                const graph = operations.moveNodes(state.graph, positions);
                const dragStart = state.dragStart ?? state.graph;
                if (!dragging) {
                    show(settle({ ...state, graph, dragStart }));
                } else if (graph !== state.graph) {
                    set({ graph, dragStart, dirty: !sameGraph(graph, state.saved) });
                }
            },

            select: (nodeIds, edgeIds = []) => {
                typing = null;
                set({ selection: { nodeIds: [...nodeIds], edgeIds: [...edgeIds] } });
            },
            copy() {
                const copied = operations.copy(get().graph, get().selection.nodeIds);
                if (copied.nodes.length > 0) {
                    set({ clipboard: copied });
                }
            },
            paste() {
                const { clipboard } = get();
                if (!clipboard) {
                    return;
                }
                const history = settle(get());
                const pasted = operations.paste(history.graph, clipboard);
                show(record(history, pasted.graph), { nodeIds: pasted.nodeIds, edgeIds: [] });
                set({ clipboard: operations.copy(pasted.graph, pasted.nodeIds) });
            },

            undo: () => {
                show(undo(settle(get())));
            },
            redo: () => {
                show(redo(settle(get())));
            },
            markSaved: (graph) => {
                typing = null;
                set({ saved: graph, dirty: !sameGraph(get().graph, graph) });
            },
            reset(graph) {
                set({ saved: graph });
                show({ past: [], graph, future: [] }, nothing);
            },
        };
    });
}
