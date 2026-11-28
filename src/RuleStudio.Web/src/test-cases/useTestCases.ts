import { useMutation } from '@tanstack/react-query';
import { useState } from 'react';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import type { components } from '@/api/schema';
import { useDraft, useRuleSet } from '@/rule-sets/queries';
import { useTestCaseList, type TestCase } from './queries';

type RunResult = components['schemas']['TestCaseRunResult'];

interface Asked {
    /** Undefined for the draft. */
    version: number | undefined;
    /** What the target was when it was run. */
    revision: string | undefined;
    cases: readonly TestCase[];
}

/**
 * The test cases tab: the list, what Run all runs against and its last answer. It lives with the page, in memory only,
 * so that the results stay while another tab is shown.
 */
export function useTestCases(ruleSetId: string) {
    const list = useTestCaseList(ruleSetId);
    const versions = useRuleSet(ruleSetId).data?.versions ?? [];
    const etag = useDraft(ruleSetId).data?.etag;
    const [version, setVersion] = useState<number>();
    // A version never changes; the stored draft does with every save.
    const revision = version === undefined ? etag : String(version);

    const run = useMutation({
        mutationFn: async (asked: Asked) =>
            expectData(
                await api.POST('/api/v1/rule-sets/{id}/test-cases/run', {
                    params: { path: { id: ruleSetId }, query: { version: asked.version } },
                }),
            ),
        // An error of a result can name members of a context.
        gcTime: 0,
    });

    const asked = run.variables;
    const current = asked !== undefined && asked.version === version && asked.revision === revision;
    const summary = current ? run.data : undefined;

    /** What the last run said about this case, unless the case was changed since. */
    function resultOf(testCase: TestCase): RunResult | undefined {
        const ran = asked?.cases.find((known) => known.id === testCase.id);
        return ran?.updatedAt === testCase.updatedAt
            ? summary?.results.find((result) => result.caseId === testCase.id)
            : undefined;
    }

    return {
        cases: list.data,
        loadError: list.error,
        reload: () => void list.refetch(),
        versions,
        version,
        setVersion,
        run: () => {
            run.mutate({ version, revision, cases: list.data ?? [] });
        },
        running: run.isPending,
        summary,
        runError: current ? run.error : null,
        resultOf,
    };
}

export type TestCases = ReturnType<typeof useTestCases>;
