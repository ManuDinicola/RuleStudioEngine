import { useQueries, useQuery } from '@tanstack/react-query';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import type { Catalog, ConditionInfo, Graph } from '@/canvas/types';

export function useCodeRules() {
    return useQuery({
        queryKey: ['code-rules'],
        queryFn: async ({ signal }) =>
            expectData(await api.GET('/api/v1/catalog/code-rules', { signal })),
    });
}

/** The conditions of a context schema that are not archived. */
export function useConditionList(contextSchema: string) {
    return useQuery({
        queryKey: ['condition-list', contextSchema],
        queryFn: async ({ signal }) =>
            expectData(
                await api.GET('/api/v1/conditions', {
                    params: { query: { contextSchema } },
                    signal,
                }),
            ),
    });
}

/**
 * What is known about the rules of a graph: the code rules of the engine and every version of the conditions the graph
 * uses. `error` is the first read that failed; the rest of the catalog is still there.
 */
export function useCatalog(graph: Graph | undefined): { catalog: Catalog; error: Error | null } {
    const codeRules = useCodeRules();
    const ids = [
        ...new Set(graph?.nodes.flatMap((node) => (node.condition ? [node.condition.id] : []))),
    ].sort();
    const conditions = useQueries({
        queries: ids.map((id) => ({
            queryKey: ['conditions', id],
            queryFn: async ({ signal }: { signal: AbortSignal }) =>
                expectData(
                    await api.GET('/api/v1/conditions/{id}', { params: { path: { id } }, signal }),
                ),
        })),
        combine: (results) => ({
            versions: results.flatMap(({ data }): ConditionInfo[] =>
                data
                    ? data.versions.map((version) => ({ ...version, id: data.id, name: data.name }))
                    : [],
            ),
            error: results.find((result) => result.error)?.error ?? null,
        }),
    });
    return {
        catalog: { codeRules: codeRules.data ?? [], conditions: conditions.versions },
        error: codeRules.error ?? conditions.error,
    };
}
