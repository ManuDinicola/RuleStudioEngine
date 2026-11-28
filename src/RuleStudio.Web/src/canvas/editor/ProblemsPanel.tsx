import { CircleAlertIcon, TriangleAlertIcon } from 'lucide-react';
import { ProblemAlert } from '@/components/ProblemAlert';
import { strings } from '@/strings';
import type { Validation } from './useValidation';

const text = strings.problems;

/** The problems of the graph. One about a node selects and centres it when clicked. */
export function ProblemsPanel({
    validation,
    names,
    onShow,
}: {
    validation: Validation;
    /** The names of the nodes the graph has now, by id. */
    names: ReadonlyMap<string, string>;
    onShow: (nodeId: string) => void;
}) {
    const { problems, error, checking, retry } = validation;
    return (
        <div className="space-y-2">
            {error && <ProblemAlert title={text.failed} error={error} onRetry={retry} />}
            {checking && <p className="text-sm text-muted-foreground">{text.checking}</p>}
            {problems?.length === 0 && !checking && <p className="text-sm">{text.none}</p>}
            {problems && problems.length > 0 && (
                <ul className="space-y-1">
                    {problems.map((problem, index) => {
                        const isError = problem.severity === 'error';
                        const Icon = isError ? CircleAlertIcon : TriangleAlertIcon;
                        const nodeId = problem.nodeId;
                        const name = nodeId === null ? undefined : names.get(nodeId);
                        const line = (
                            <>
                                <Icon
                                    aria-hidden="true"
                                    className={`mt-0.5 size-4 shrink-0 ${isError ? 'text-red-700' : 'text-amber-700'}`}
                                />
                                <span>
                                    <span className="font-semibold">
                                        {isError ? text.error : text.warning}
                                        {name !== undefined && `, ${name}`}:
                                    </span>{' '}
                                    {problem.message}{' '}
                                    <code className="text-xs text-muted-foreground">
                                        {problem.code}
                                    </code>
                                </span>
                            </>
                        );
                        return (
                            <li key={index} className="text-sm">
                                {nodeId !== null && name !== undefined ? (
                                    <button
                                        type="button"
                                        className="flex w-full gap-2 rounded-md px-2 py-1 text-left hover:bg-accent focus-visible:outline-2 focus-visible:outline-blue-600"
                                        onClick={() => {
                                            onShow(nodeId);
                                        }}
                                    >
                                        {line}
                                    </button>
                                ) : (
                                    <p className="flex gap-2 px-2 py-1">{line}</p>
                                )}
                            </li>
                        );
                    })}
                </ul>
            )}
        </div>
    );
}
