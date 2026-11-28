import type { Graph } from '@/canvas/types';

type Members = Record<string, unknown>;

/** Whether two JSON values are equal. The order of the members of an object does not count. */
export function sameValue(a: unknown, b: unknown): boolean {
    if (a === b) {
        return true;
    }
    if (typeof a !== 'object' || typeof b !== 'object' || a === null || b === null) {
        return false;
    }
    if (Array.isArray(a) || Array.isArray(b)) {
        return (
            Array.isArray(a) &&
            Array.isArray(b) &&
            a.length === b.length &&
            a.every((item, index) => sameValue(item, b[index]))
        );
    }
    const keys = new Set([...Object.keys(a), ...Object.keys(b)]);
    return [...keys].every((key) => sameValue((a as Members)[key], (b as Members)[key]));
}

// By id, and without the members that are null: the host may write either where the editor leaves a member out.
function byId(items: readonly { id: string }[]): Members {
    return Object.fromEntries(
        items.map((item) => [
            item.id,
            Object.fromEntries(
                Object.entries(item as Members).filter(([, value]) => value !== null),
            ),
        ]),
    );
}

/** Whether two graphs say the same. The order of the lists of nodes and edges does not count. */
export function sameGraph(a: Graph, b: Graph): boolean {
    return (
        a === b ||
        sameValue(
            { ...a, nodes: byId(a.nodes), edges: byId(a.edges) },
            { ...b, nodes: byId(b.nodes), edges: byId(b.edges) },
        )
    );
}
