import { nodeSize } from '@/canvas/layout';
import type { Graph, GraphNode } from '@/canvas/types';

type NewNode = Omit<GraphNode, 'id' | 'position'>;

const gap = 16;

function sizeOf(node: NewNode) {
    return nodeSize({ ...node, id: '', position: { x: 0, y: 0 } });
}

/** The position, top left, that puts the middle of a node at `point`. */
export function centredAt(node: NewNode, point: GraphNode['position']): GraphNode['position'] {
    const { width, height } = sizeOf(node);
    return { x: Math.round(point.x - width / 2), y: Math.round(point.y - height / 2) };
}

/**
 * Where a node added without a pointer goes: at `point`, or as far below it as it takes not to cover another node.
 */
export function freePosition(
    graph: Graph,
    node: NewNode,
    point: GraphNode['position'],
): GraphNode['position'] {
    const size = sizeOf(node);
    const position = centredAt(node, point);
    for (;;) {
        const covered = graph.nodes.find((other) => {
            const { width, height } = nodeSize(other);
            return (
                position.x < other.position.x + width &&
                other.position.x < position.x + size.width &&
                position.y < other.position.y + height &&
                other.position.y < position.y + size.height
            );
        });
        if (!covered) {
            return position;
        }
        // Always further down than before, so this ends.
        position.y = Math.ceil(covered.position.y + nodeSize(covered).height + gap);
    }
}
