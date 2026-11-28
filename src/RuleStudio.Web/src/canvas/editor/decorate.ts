import type { CanvasEdge, CanvasNode, NodeUpdate } from '@/canvas/flow';
import type { Graph } from '@/canvas/types';
import { strings } from '@/strings';
import { canConnect } from './rules';
import type { Selection } from './store';

/** The end of a line that is being drawn: the node it started at, and which of its handles. */
export interface Connecting {
    nodeId: string;
    handleType: 'source' | 'target';
}

export type Sizes = Record<string, { width: number; height: number }>;

export const greyedClass = 'opacity-35 grayscale';

/** What a screen reader says for a node, with what it did in a test run. */
function label(name: string | undefined, result: CanvasNode['data']['result']): string | undefined {
    if (!result) {
        return name;
    }
    const outcome = strings.testRun.outcomes[result.result] ?? result.result;
    return `${name ?? ''}. ${result.reason ? `${outcome}: ${result.reason}` : outcome}`;
}

/** The nodes the line that is being drawn may not end at (SPEC 2 section 6.3). */
export function invalidTargets(graph: Graph, { nodeId, handleType }: Connecting): Set<string> {
    return new Set(
        graph.nodes
            .map((node) => node.id)
            .filter(
                (other) =>
                    other !== nodeId &&
                    !(handleType === 'source'
                        ? canConnect(graph, nodeId, other)
                        : canConnect(graph, other, nodeId)),
            ),
    );
}

/**
 * Adds what the editor knows to the nodes and edges of the graph: the selection, the sizes React Flow measured (it
 * loses track of the handles without them), and which nodes are greyed out while a line is drawn.
 */
export function decorate(
    flow: { nodes: CanvasNode[]; edges: CanvasEdge[] },
    selection: Selection,
    sizes: Sizes,
    greyed: ReadonlySet<string>,
    names: ReadonlyMap<string, string>,
    errors: ReadonlyMap<string, string[]> = new Map(),
    updates: ReadonlyMap<string, NodeUpdate> = new Map(),
): { nodes: CanvasNode[]; edges: CanvasEdge[] } {
    return {
        nodes: flow.nodes.map((node) => ({
            ...node,
            data: { ...node.data, errors: errors.get(node.id), update: updates.get(node.id) },
            selected: selection.nodeIds.includes(node.id),
            ariaLabel: label(names.get(node.id), node.data.result),
            // The decision cannot be deleted.
            deletable: node.type !== 'decision',
            measured: sizes[node.id],
            className: greyed.has(node.id) ? greyedClass : undefined,
        })),
        edges: flow.edges.map((edge) => ({
            ...edge,
            selected: selection.edgeIds.includes(edge.id),
        })),
    };
}
