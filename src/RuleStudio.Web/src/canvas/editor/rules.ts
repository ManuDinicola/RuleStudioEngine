import { inputsByTarget } from '@/canvas/inputs';
import type { Graph } from '@/canvas/types';

/**
 * Whether a line from the output of `source` to `target` may be drawn (SPEC 2 section 6.3). Edges to or from missing
 * nodes are not drawn, so they do not count. React Flow's `isValidConnection` can call this as it is.
 */
export function canConnect(graph: Graph, source: string, target: string): boolean {
    const types = new Map(graph.nodes.map((node) => [node.id, node]));
    const from = types.get(source);
    const to = types.get(target);
    if (!from || !to || source === target || from.type === 'decision') {
        return false;
    }
    if (to.type !== 'decision' && to.type !== 'gate') {
        return false;
    }

    const inputs = inputsByTarget(graph);
    const singleInput = to.type === 'decision' || to.operator === 'not';
    if (singleInput && inputs.has(target)) {
        return false;
    }

    const edges = [...inputs.values()].flat();
    if (edges.some((edge) => edge.source === source)) {
        return false;
    }

    // The new edge would close a cycle if the source can already be reached from the target.
    const reached = new Set([target]);
    for (const id of reached) {
        for (const edge of edges) {
            if (edge.source === id) {
                reached.add(edge.target);
            }
        }
    }
    return !reached.has(source);
}

/** Whether `target` may replace the output of a node: what the "Output connects to" list offers. */
export function canSetOutput(graph: Graph, nodeId: string, target: string): boolean {
    const edges = graph.edges.filter((edge) => edge.source !== nodeId);
    return canConnect({ ...graph, edges }, nodeId, target);
}
