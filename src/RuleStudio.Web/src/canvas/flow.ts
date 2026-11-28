import type { Edge, Node } from '@xyflow/react';
import { inputsByTarget } from './inputs';
import { nodeSize } from './layout';
import type { Catalog, CodeRule, ConditionInfo, Graph, GraphNode, Overlay } from './types';

export interface CanvasNodeData extends Record<string, unknown> {
    node: GraphNode;
    /** The name of the rule set, which the decision shows. */
    title: string;
    codeRule?: CodeRule;
    condition?: ConditionInfo;
    result?: Overlay[string];
    /** The messages of the node's problems of severity error, which an editor adds. */
    errors?: string[];
    /** The newer version a condition node can be updated to, which an editor adds. */
    update?: NodeUpdate;
}

export interface NodeUpdate {
    version: number;
    /** What the button that updates the node is called. */
    label: string;
    apply: () => void;
}

export type CanvasNode = Node<CanvasNodeData>;

/** `rank` is the place of an input among those of its gate, from 1. The edge into the decision has none. */
export type CanvasEdge = Edge<{ rank?: number }, 'rank'>;

/** The graph as React Flow takes it. */
export function toFlow(
    graph: Graph,
    catalog: Catalog,
    title: string,
    overlay?: Overlay,
): { nodes: CanvasNode[]; edges: CanvasEdge[] } {
    const types = new Map(graph.nodes.map((node) => [node.id, node.type]));
    const ranks = new Map<string, number>();
    for (const [target, edges] of inputsByTarget(graph)) {
        if (types.get(target) === 'gate') {
            edges.forEach((edge, index) => ranks.set(edge.id, index + 1));
        }
    }
    return {
        nodes: graph.nodes.map((node) => ({
            id: node.id,
            type: node.type,
            position: { ...node.position },
            // Known sizes: the view can be fitted before anything is measured.
            ...nodeSize(node),
            data: {
                node,
                title,
                codeRule: catalog.codeRules.find((rule) => rule.id === node.rule),
                condition: catalog.conditions.find(
                    (known) =>
                        known.id === node.condition?.id && known.version === node.condition.version,
                ),
                result: overlay?.[node.id],
            },
        })),
        edges: graph.edges
            .filter((edge) => types.has(edge.source) && types.has(edge.target))
            .map((edge) => ({
                id: edge.id,
                source: edge.source,
                target: edge.target,
                type: 'rank',
                data: { rank: ranks.get(edge.id) },
            })),
    };
}
