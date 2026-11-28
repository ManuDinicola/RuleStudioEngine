import { inputsByTarget } from './inputs';
import type { Graph, GraphNode } from './types';

// Every column is as wide as a rule card, and every row is higher than the highest node.
const cardWidth = 240;
const columnWidth = cardWidth + 80;
const rowHeight = 112;

const sizes: Record<string, { width: number; height: number }> = {
    decision: { width: 220, height: 96 },
    gate: { width: 96, height: 44 },
    condition: { width: cardWidth, height: 84 },
    codeRule: { width: cardWidth, height: 84 },
};

/** The fixed size of a node as it is drawn. */
export function nodeSize(node: GraphNode): { width: number; height: number } {
    return sizes[node.type] ?? { width: cardWidth, height: 84 };
}

/** A graph the host built, such as an imported one, has every node at (0,0). */
export function needsLayout(graph: Graph): boolean {
    return graph.nodes.every((node) => node.position.x === 0 && node.position.y === 0);
}

/** The graph as it can be drawn: laid out when it has no positions. */
export function positioned(graph: Graph): Graph {
    return needsLayout(graph) ? autoLayout(graph) : graph;
}

/**
 * The tree from left to right towards the decision, the inputs of a gate top to bottom in run order and the gate
 * centred between the first and the last. Nodes that do not lead to the decision are in a column on the far left.
 * The same graph always gets the same positions.
 */
export function autoLayout(graph: Graph): Graph {
    const inputs = inputsByTarget(graph);
    /** Column counted from the decision, and the vertical middle. */
    const tree = new Map<string, { depth: number; middle: number }>();
    const visited = new Set<string>();
    let rows = 0;
    let deepest = 0;

    // A node is placed where it is first reached, which also ends a cycle.
    function place(id: string, depth: number): number {
        visited.add(id);
        deepest = Math.max(deepest, depth);
        const middles: number[] = [];
        for (const edge of inputs.get(id) ?? []) {
            if (!visited.has(edge.source)) {
                middles.push(place(edge.source, depth + 1));
            }
        }
        const [first] = middles;
        const last = middles.at(-1);
        const middle =
            first === undefined || last === undefined
                ? rows++ * rowHeight + rowHeight / 2
                : (first + last) / 2;
        tree.set(id, { depth, middle });
        return middle;
    }

    const decision = graph.nodes.find((node) => node.type === 'decision');
    if (decision) {
        place(decision.id, 0);
    }
    const shift = graph.nodes.some((node) => !tree.has(node.id)) ? columnWidth : 0;
    let detached = 0;
    return {
        ...graph,
        nodes: graph.nodes.map((node) => {
            const { width, height } = nodeSize(node);
            const placed = tree.get(node.id);
            const left = placed ? shift + (deepest - placed.depth) * columnWidth : 0;
            const middle = placed ? placed.middle : detached++ * rowHeight + rowHeight / 2;
            return {
                ...node,
                position: { x: left + (cardWidth - width) / 2, y: middle - height / 2 },
            };
        }),
    };
}
