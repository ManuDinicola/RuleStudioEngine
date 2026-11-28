import { useId } from 'react';
import { ApiError } from '@/api/api-error';
import type { components } from '@/api/schema';
import { ProblemAlert } from '@/components/ProblemAlert';
import { asObject } from '@/conditions/schema-fields';
import { strings } from '@/strings';
import { isStale } from './useDraftSaving';

const text = strings.publish;

type Result = components['schemas']['TestCaseRunResult'];

/** Why the host did not publish: its detail, the problems of the graph, or the test cases that failed. */
export function PublishRefusal({ error }: { error: Error }) {
    const label = useId();
    if (isStale(error)) {
        return (
            <p role="alert" className="text-sm text-destructive">
                {text.stale}
            </p>
        );
    }
    const results = error instanceof ApiError ? asObject(error.body)?.results : undefined;
    const failed = Array.isArray(results)
        ? (results as Result[]).filter((result) => !result.passed)
        : [];
    return (
        <div className="space-y-2">
            <ProblemAlert title={text.failed} error={error} />
            {failed.length > 0 && (
                <div className="space-y-1 text-sm">
                    <p id={label} className="font-medium">
                        {text.failedCases}
                    </p>
                    <ul aria-labelledby={label} className="list-disc pl-5 text-destructive">
                        {failed.map((result) => (
                            <li key={result.caseId} className="break-words">
                                {text.failedCase(
                                    result.name,
                                    decision(result.expected),
                                    outcome(result),
                                )}
                            </li>
                        ))}
                    </ul>
                </div>
            )}
        </div>
    );
}

const decision = (value: boolean) => (value ? strings.canvas.true : strings.canvas.false);

const outcome = (result: Result) =>
    typeof result.actual === 'boolean'
        ? strings.testCases.decided(decision(result.actual))
        : strings.testCases.failedWith(result.error);
