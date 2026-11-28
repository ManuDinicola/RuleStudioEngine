import type { ConditionInfo, Graph } from '@/canvas/types';

/**
 * By node id: the version a condition node can be updated to. `latest` holds the newest version of each condition that
 * is not archived.
 */
export function newerVersions(graph: Graph, latest: readonly ConditionInfo[]): Map<string, number> {
    const versions = new Map(latest.map((condition) => [condition.id, condition.version]));
    return new Map(
        graph.nodes.flatMap((node): [string, number][] => {
            const newest = node.condition ? versions.get(node.condition.id) : undefined;
            return node.condition && newest !== undefined && newest > node.condition.version
                ? [[node.id, newest]]
                : [];
        }),
    );
}
