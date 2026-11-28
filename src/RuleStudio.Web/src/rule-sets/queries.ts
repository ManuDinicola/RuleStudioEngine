import { useQuery } from '@tanstack/react-query';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import type { components } from '@/api/schema';

export type RuleSetListItem = components['schemas']['RuleSetListItem'];

export const ruleSetsKey = ['rule-sets'] as const;

export function useRuleSets() {
    return useQuery({
        queryKey: ruleSetsKey,
        queryFn: async ({ signal }) => expectData(await api.GET('/api/v1/rule-sets', { signal })),
    });
}

export function useRuleSet(id: string) {
    return useQuery({
        queryKey: [...ruleSetsKey, id],
        queryFn: async ({ signal }) =>
            expectData(
                await api.GET('/api/v1/rule-sets/{id}', { params: { path: { id } }, signal }),
            ),
    });
}

/** The draft, or what a new draft would start from (`exists` is false). */
export function useDraft(id: string) {
    return useQuery({
        queryKey: [...ruleSetsKey, id, 'draft'],
        queryFn: async ({ signal }) =>
            expectData(
                await api.GET('/api/v1/rule-sets/{id}/draft', { params: { path: { id } }, signal }),
            ),
    });
}

/** The context schemas of the engine. The host asks the engine, so this fails when the engine does not answer. */
export function useContextSchemas() {
    return useQuery({
        queryKey: ['context-schemas'],
        queryFn: async ({ signal }) =>
            expectData(await api.GET('/api/v1/catalog/context-schemas', { signal })),
    });
}
