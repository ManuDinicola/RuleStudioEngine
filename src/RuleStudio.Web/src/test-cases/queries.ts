import { useQuery } from '@tanstack/react-query';
import { api } from '@/api/client';
import type { components } from '@/api/schema';
import { parseExact } from './parse-exact';

export type TestCase = components['schemas']['TestCaseItem'];

export const testCasesKey = (ruleSetId: string) => ['test-cases', ruleSetId] as const;

/** The test cases of a rule set, by name. */
export function useTestCaseList(ruleSetId: string) {
    return useQuery({
        queryKey: testCasesKey(ruleSetId),
        queryFn: async ({ signal }) => {
            const { data } = await api.GET('/api/v1/rule-sets/{id}/test-cases', {
                params: { path: { id: ruleSetId } },
                parseAs: 'text',
                signal,
            });
            return parseExact(String(data)) as TestCase[];
        },
        // Off: it would rebuild changed values as plain objects, and a number kept as written (see parseExact) would
        // become `{ "rawJSON": … }`.
        structuralSharing: false,
        // The contexts may hold personal data: they leave memory with the page that shows them.
        gcTime: 0,
    });
}
