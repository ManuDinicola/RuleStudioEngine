import { queryOptions, useQuery } from '@tanstack/react-query';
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

/** A draft with the entity tag a save of it must name. */
export type Draft = components['schemas']['DraftResponse'] & { etag: string };

/** The draft of an answer of the host, with its entity tag. */
export function readDraft(answer: {
    data?: components['schemas']['DraftResponse'];
    response: Response;
}): Draft {
    return { ...expectData(answer), etag: answer.response.headers.get('ETag') ?? '' };
}

export function versionQuery(id: string, version: number) {
    return queryOptions({
        queryKey: [...ruleSetsKey, id, 'versions', version],
        queryFn: async ({ signal }) =>
            expectData(
                await api.GET('/api/v1/rule-sets/{id}/versions/{version}', {
                    params: { path: { id, version } },
                    signal,
                }),
            ),
    });
}

export function draftQuery(id: string) {
    return queryOptions({
        queryKey: [...ruleSetsKey, id, 'draft'],
        queryFn: async ({ signal }) =>
            readDraft(
                await api.GET('/api/v1/rule-sets/{id}/draft', { params: { path: { id } }, signal }),
            ),
        // An editor starts from the first draft it gets, so that must not be an old one from the cache.
        gcTime: 0,
    });
}

/** The draft, or what a new draft would start from (`exists` is false). */
export function useDraft(id: string) {
    return useQuery(draftQuery(id));
}

/** The context schemas of the engine. The host asks the engine, so this fails when the engine does not answer. */
export function useContextSchemas() {
    return useQuery({
        queryKey: ['context-schemas'],
        queryFn: async ({ signal }) =>
            expectData(await api.GET('/api/v1/catalog/context-schemas', { signal })),
    });
}
