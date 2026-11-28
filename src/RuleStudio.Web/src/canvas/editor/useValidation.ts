import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import type { Graph } from '@/canvas/types';

export const validationDelay = 500;

/**
 * The host's problems of the graph, read again 500 ms after the last change. Answers are kept by the graph they are
 * about, so one about an older graph is never shown for a newer one; its call is aborted. Until the answer comes, the
 * previous problems stay and `checking` is true.
 */
export function useValidation(ruleSetId: string, graph: Graph) {
    const [settled, setSettled] = useState(graph);
    useEffect(() => {
        if (graph === settled) {
            return;
        }
        const timer = setTimeout(() => {
            setSettled(graph);
        }, validationDelay);
        return () => {
            clearTimeout(timer);
        };
    }, [graph, settled]);

    const query = useQuery({
        queryKey: ['validation', ruleSetId, settled],
        queryFn: async ({ signal }) =>
            expectData(
                await api.POST('/api/v1/rule-sets/{id}/draft/validate', {
                    params: { path: { id: ruleSetId } },
                    body: settled,
                    signal,
                }),
            ).problems,
        placeholderData: keepPreviousData,
        gcTime: 0,
        refetchOnWindowFocus: false,
    });

    return {
        /** Not known before the first answer, and after a check that failed. */
        problems: query.error ? undefined : query.data,
        error: query.error,
        checking: graph !== settled || query.isFetching,
        retry: () => {
            void query.refetch();
        },
    };
}

export type Validation = ReturnType<typeof useValidation>;
