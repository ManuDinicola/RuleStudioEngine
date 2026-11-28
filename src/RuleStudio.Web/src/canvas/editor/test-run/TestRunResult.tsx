import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import type { TestRun } from './useTestRun';

const text = strings.testRun;

/** The outcome of the last run in words, with a way to each node. */
export function TestRunResult({
    outcome,
    names,
    onShow,
}: {
    outcome: NonNullable<TestRun['outcome']>;
    names: ReadonlyMap<string, string>;
    onShow: (nodeId: string) => void;
}) {
    return (
        <>
            <p className="font-semibold">
                {outcome.decision === null
                    ? text.noDecision
                    : text.decision(outcome.decision ? strings.canvas.true : strings.canvas.false)}
            </p>
            {outcome.durationMs !== null && (
                <p className="text-xs text-muted-foreground">{text.duration(outcome.durationMs)}</p>
            )}
            <ul className="mt-2 space-y-1">
                {outcome.nodes.map(({ nodeId, result, reason }, index) =>
                    nodeId === null || nodeId === 'decision' ? null : (
                        <li key={index}>
                            <Button
                                variant="link"
                                size="sm"
                                className="h-auto p-0"
                                onClick={() => {
                                    onShow(nodeId);
                                }}
                            >
                                {names.get(nodeId) ?? nodeId}
                            </Button>
                            {` — ${text.outcomes[result] ?? result}`}
                            {reason && <span className="text-muted-foreground">: {reason}</span>}
                        </li>
                    ),
                )}
            </ul>
        </>
    );
}
