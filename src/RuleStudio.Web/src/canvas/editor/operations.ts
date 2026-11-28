/**
 * The changes an editor makes to a graph. Each returns a new graph, or the very graph it was given when there is
 * nothing to change or the change is not allowed; the history relies on that.
 */
import { inputsByTarget } from '@/canvas/inputs';
import type { Graph, GraphEdge, GraphNode } from '@/canvas/types';
import { newEdgeId, newNodeId } from './ids';
import { canConnect, canSetOutput } from './rules';
import { sameValue } from './same';

export type Positions = Record<string, GraphNode['position']>;

/** Copied nodes and the edges between them. */
export type Clipboard = Pick<Graph, 'nodes' | 'edges'>;

const switchable = ['and', 'or', 'xor'];

export function addNode(graph: Graph, node: GraphNode): Graph {
    if (node.type === 'decision' || graph.nodes.some((known) => known.id === node.id)) {
        return graph;
    }
    return { ...graph, nodes: [...graph.nodes, node] };
}

/** Removes nodes and their edges. The decision stays. */
export function removeNodes(graph: Graph, nodeIds: readonly string[]): Graph {
    const removed = new Set(
        graph.nodes
            .filter((node) => node.type !== 'decision' && nodeIds.includes(node.id))
            .map((node) => node.id),
    );
    if (removed.size === 0) {
        return graph;
    }
    return {
        ...graph,
        nodes: graph.nodes.filter((node) => !removed.has(node.id)),
        edges: graph.edges.filter((edge) => !removed.has(edge.source) && !removed.has(edge.target)),
    };
}

/** A new input of a gate runs after the others. */
export function connect(graph: Graph, source: string, target: string): Graph {
    if (!canConnect(graph, source, target)) {
        return graph;
    }
    const edge: GraphEdge = { id: newEdgeId(), source, target };
    if (graph.nodes.some((node) => node.id === target && node.type === 'gate')) {
        const inputs = inputsByTarget(graph).get(target) ?? [];
        edge.order = Math.max(0, ...inputs.map((input) => input.order ?? 0)) + 10;
    }
    return { ...graph, edges: [...graph.edges, edge] };
}

export function disconnect(graph: Graph, edgeIds: readonly string[]): Graph {
    const edges = graph.edges.filter((edge) => !edgeIds.includes(edge.id));
    return edges.length === graph.edges.length ? graph : { ...graph, edges };
}

/** Makes `targetId` the one output of a node, or with null leaves it without. */
export function setOutput(graph: Graph, nodeId: string, targetId: string | null): Graph {
    const outputs = graph.edges.filter((edge) => edge.source === nodeId);
    const without = () =>
        disconnect(
            graph,
            outputs.map((edge) => edge.id),
        );
    if (targetId === null) {
        return without();
    }
    // The edge stays as it is, so the node keeps its place among the inputs.
    const unchanged = outputs.length === 1 && outputs[0]?.target === targetId;
    return unchanged || !canSetOutput(graph, nodeId, targetId)
        ? graph
        : connect(without(), nodeId, targetId);
}

/** Moves an input of a gate `delta` places, as far as the ends, and rewrites the orders as 10, 20, 30… */
export function reorderInput(graph: Graph, gateId: string, edgeId: string, delta: number): Graph {
    if (!graph.nodes.some((node) => node.id === gateId && node.type === 'gate')) {
        return graph;
    }
    const inputs = (inputsByTarget(graph).get(gateId) ?? []).map((edge) => edge.id);
    const from = inputs.indexOf(edgeId);
    const to = Math.min(Math.max(from + delta, 0), inputs.length - 1);
    if (from < 0 || to === from) {
        return graph;
    }
    inputs.splice(from, 1);
    inputs.splice(to, 0, edgeId);
    return {
        ...graph,
        edges: graph.edges.map((edge) => {
            const index = inputs.indexOf(edge.id);
            return index < 0 ? edge : { ...edge, order: (index + 1) * 10 };
        }),
    };
}

function replaceNode(graph: Graph, nodeId: string, change: (node: GraphNode) => GraphNode): Graph {
    return withNodes(
        graph,
        graph.nodes.map((node) => (node.id === nodeId ? change(node) : node)),
    );
}

/** The graph with these nodes, or the graph itself when each of them is the one it already has. */
function withNodes(graph: Graph, nodes: GraphNode[]): Graph {
    return nodes.every((node, index) => node === graph.nodes[index]) ? graph : { ...graph, nodes };
}

/** Switches a gate between AND, OR and XOR; its inputs stay. NOT is never switched from or to. */
export function setOperator(graph: Graph, nodeId: string, operator: string): Graph {
    return replaceNode(graph, nodeId, (node) =>
        node.type === 'gate' &&
        node.operator !== operator &&
        switchable.includes(node.operator ?? '') &&
        switchable.includes(operator)
            ? { ...node, operator }
            : node,
    );
}

/** Sets the parameters of a code rule: an object, or undefined for none. */
export function setParameters(graph: Graph, nodeId: string, parameters: unknown): Graph {
    const usable =
        parameters === undefined ||
        (typeof parameters === 'object' && parameters !== null && !Array.isArray(parameters));
    return replaceNode(graph, nodeId, (node) => {
        if (!usable || node.type !== 'codeRule' || sameValue(node.parameters, parameters)) {
            return node;
        }
        const next: GraphNode = { ...node, parameters };
        if (parameters === undefined) {
            delete next.parameters;
        }
        return next;
    });
}

export function setConditionVersion(graph: Graph, nodeId: string, version: number): Graph {
    return replaceNode(graph, nodeId, (node) =>
        node.type === 'condition' &&
        node.condition &&
        node.condition.version !== version &&
        Number.isInteger(version) &&
        version >= 1
            ? { ...node, condition: { ...node.condition, version } }
            : node,
    );
}

export function moveNodes(graph: Graph, positions: Positions): Graph {
    const nodes = graph.nodes.map((node) => {
        const position = Object.hasOwn(positions, node.id) ? positions[node.id] : undefined;
        if (
            !position ||
            !Number.isFinite(position.x) ||
            !Number.isFinite(position.y) ||
            (position.x === node.position.x && position.y === node.position.y)
        ) {
            return node;
        }
        return { ...node, position: { x: position.x, y: position.y } };
    });
    return withNodes(graph, nodes);
}

/** The named nodes, without the decision, and the edges that stay among them. */
export function copy(graph: Graph, nodeIds: readonly string[]): Clipboard {
    const nodes = graph.nodes.filter(
        (node) => node.type !== 'decision' && nodeIds.includes(node.id),
    );
    const ids = new Set(nodes.map((node) => node.id));
    const edges = graph.edges.filter((edge) => ids.has(edge.source) && ids.has(edge.target));
    return structuredClone({ nodes, edges });
}

/** Adds what was copied under new ids, a little to the right and down. */
export function paste(
    graph: Graph,
    clipboard: Clipboard,
    offset = 40,
): { graph: Graph; nodeIds: string[] } {
    if (clipboard.nodes.length === 0) {
        return { graph, nodeIds: [] };
    }
    const ids = new Map(clipboard.nodes.map((node) => [node.id, newNodeId()]));
    const renamed = (id: string) => ids.get(id) ?? id;
    const { nodes, edges } = structuredClone(clipboard);
    return {
        graph: {
            ...graph,
            nodes: [
                ...graph.nodes,
                ...nodes.map((node) => ({
                    ...node,
                    id: renamed(node.id),
                    position: { x: node.position.x + offset, y: node.position.y + offset },
                })),
            ],
            edges: [
                ...graph.edges,
                ...edges.map((edge) => ({
                    ...edge,
                    id: newEdgeId(),
                    source: renamed(edge.source),
                    target: renamed(edge.target),
                })),
            ],
        },
        nodeIds: [...ids.values()],
    };
}
