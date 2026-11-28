import type { Catalog, Graph, GraphNode } from '@/canvas/types';
import { strings } from '@/strings';

function plainName(node: GraphNode, catalog: Catalog): string {
    switch (node.type) {
        case 'decision':
            return strings.canvas.decision;
        case 'gate':
            return node.operator?.toUpperCase() ?? node.id;
        case 'condition':
            return (
                catalog.conditions.find((known) => known.id === node.condition?.id)?.name ??
                node.condition?.id ??
                node.id
            );
        default:
            return (
                catalog.codeRules.find((rule) => rule.id === node.rule)?.displayName ??
                node.rule ??
                node.id
            );
    }
}

/**
 * What lists and screen readers call each node, by id. Nodes that would share a name, such as two OR gates, are numbered
 * in the order of the graph.
 */
export function nodeNames(graph: Graph, catalog: Catalog): Map<string, string> {
    const plain = graph.nodes.map((node) => [node.id, plainName(node, catalog)] as const);
    const total = new Map<string, number>();
    for (const [, name] of plain) {
        total.set(name, (total.get(name) ?? 0) + 1);
    }
    const seen = new Map<string, number>();
    return new Map(
        plain.map(([id, name]) => {
            if (total.get(name) === 1) {
                return [id, name];
            }
            const number = (seen.get(name) ?? 0) + 1;
            seen.set(name, number);
            return [id, `${name} ${String(number)}`];
        }),
    );
}
