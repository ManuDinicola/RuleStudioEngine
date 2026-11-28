import type { Graph, GraphEdge } from './types';

/**
 * The incoming edges of every node that has some, in run order. Edges from or to missing nodes are left out: an
 * imported or half-built graph may have them.
 */
export function inputsByTarget(graph: Graph): Map<string, GraphEdge[]> {
    const ids = new Set(graph.nodes.map((node) => node.id));
    const inputs = new Map<string, GraphEdge[]>();
    for (const edge of graph.edges) {
        if (!ids.has(edge.source) || !ids.has(edge.target)) {
            continue;
        }
        const known = inputs.get(edge.target);
        if (known) {
            known.push(edge);
        } else {
            inputs.set(edge.target, [edge]);
        }
    }
    for (const edges of inputs.values()) {
        edges.sort((a, b) => (a.order ?? 0) - (b.order ?? 0) || a.source.localeCompare(b.source));
    }
    return inputs;
}
