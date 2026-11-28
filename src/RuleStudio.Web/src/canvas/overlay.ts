import type { components } from '@/api/schema';
import type { Graph, Overlay } from './types';

/** What each node of a test run did, by canvas node id. */
export function toOverlay(outcome: components['schemas']['TestRunOutcome']): Overlay {
    return Object.fromEntries(
        outcome.nodes.flatMap((node) => (node.nodeId === null ? [] : [[node.nodeId, node]])),
    );
}

/** What of a graph a run depends on: two graphs that differ only in positions have the same key. */
export function logicKey(graph: Graph): string {
    return JSON.stringify({
        ...graph,
        nodes: graph.nodes.map((node) => ({ ...node, position: undefined })),
    });
}
