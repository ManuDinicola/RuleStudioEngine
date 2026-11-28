import { useQuery } from '@tanstack/react-query';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import type { components } from '@/api/schema';

export type ConditionItem = components['schemas']['ConditionItem'];
export type ConditionDetail = components['schemas']['ConditionDetailResponse'];

/** The prefix of every list of conditions, also the palette's. */
export const conditionListKey = ['condition-list'] as const;

/** The key of one condition; the editor's catalog uses it too. */
export const conditionKey = (id: string) => ['conditions', id] as const;

export function useConditions() {
    return useQuery({
        queryKey: conditionListKey,
        queryFn: async ({ signal }) => expectData(await api.GET('/api/v1/conditions', { signal })),
    });
}

export function useCondition(id: string | undefined) {
    return useQuery({
        queryKey: conditionKey(id ?? ''),
        enabled: id !== undefined,
        // A new version is based on the newest one, so an old answer from the cache will not do.
        refetchOnMount: 'always',
        queryFn: async ({ signal }) =>
            expectData(
                await api.GET('/api/v1/conditions/{id}', {
                    params: { path: { id: id ?? '' } },
                    signal,
                }),
            ),
    });
}

export function useConditionUsages(id: string) {
    return useQuery({
        queryKey: [...conditionKey(id), 'usages'],
        queryFn: async ({ signal }) =>
            expectData(
                await api.GET('/api/v1/conditions/{id}/usages', {
                    params: { path: { id } },
                    signal,
                }),
            ),
    });
}
