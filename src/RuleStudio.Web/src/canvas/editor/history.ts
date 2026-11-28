import type { Graph } from '@/canvas/types';

/** The number of earlier graphs that undo can go back to. */
export const historyLimit = 100;

export interface History {
    /** Earlier graphs, the latest last. */
    past: Graph[];
    graph: Graph;
    /** Undone graphs, the next one to redo first. */
    future: Graph[];
}

/** The history after a change. A change that returned the same graph is none, and keeps what can be redone. */
export function record(history: History, graph: Graph): History {
    return graph === history.graph
        ? history
        : { past: [...history.past, history.graph].slice(-historyLimit), graph, future: [] };
}

export function undo(history: History): History {
    const graph = history.past.at(-1);
    return graph
        ? { past: history.past.slice(0, -1), graph, future: [history.graph, ...history.future] }
        : history;
}

export function redo(history: History): History {
    const [graph, ...future] = history.future;
    return graph ? { past: [...history.past, history.graph], graph, future } : history;
}
