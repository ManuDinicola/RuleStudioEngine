import { useState } from 'react';
import { ContextProblemAlert } from '@/components/ContextProblemAlert';
import { JsonEditor } from '@/components/json-editor/JsonEditor';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import { SaveTestCaseDialog } from './SaveTestCaseDialog';
import { TestRunResult } from './TestRunResult';
import type { TestRun } from './useTestRun';

const text = strings.testRun;

/** The test run tab: the context, Run, the outcome and Save as test case (SPEC 2 section 6.6). */
export function TestRunPanel({
    ruleSetId,
    testRun,
    names,
    onShow,
}: {
    ruleSetId: string;
    testRun: TestRun;
    names: ReadonlyMap<string, string>;
    onShow: (nodeId: string) => void;
}) {
    const [saving, setSaving] = useState(false);
    const [saved, setSaved] = useState('');
    return (
        <div className="grid gap-4 lg:grid-cols-2">
            <div className="min-w-0 space-y-2">
                <p className="text-sm font-semibold text-amber-800">{text.fictitious}</p>
                {testRun.schemaError && (
                    <ProblemAlert title={text.schemaFailed} error={testRun.schemaError} />
                )}
                <JsonEditor
                    className="h-56"
                    label={text.context}
                    value={testRun.context}
                    schema={testRun.schema}
                    onChange={testRun.setContext}
                />
                {testRun.invalid && (
                    <p role="alert" className="text-sm text-destructive">
                        {testRun.invalid}
                    </p>
                )}
                <div className="flex flex-wrap gap-2">
                    <Button size="sm" disabled={testRun.running} onClick={testRun.run}>
                        {testRun.running ? text.running : text.run}
                    </Button>
                    <Button
                        variant="outline"
                        size="sm"
                        onClick={() => {
                            if (testRun.check()) {
                                setSaved('');
                                setSaving(true);
                            }
                        }}
                    >
                        {text.saveCase}
                    </Button>
                </div>
                <p role="status" className="text-sm">
                    {saved}
                </p>
            </div>
            <section aria-label={text.results} aria-live="polite" className="min-w-0 text-sm">
                {testRun.error ? (
                    <ContextProblemAlert title={text.failed} error={testRun.error} />
                ) : testRun.outcome ? (
                    <TestRunResult outcome={testRun.outcome} names={names} onShow={onShow} />
                ) : (
                    <p className="text-muted-foreground">{text.hint}</p>
                )}
            </section>
            {saving && (
                <SaveTestCaseDialog
                    ruleSetId={ruleSetId}
                    context={testRun.context}
                    decision={testRun.decision}
                    onSaved={(name) => {
                        setSaved(text.saved(name));
                    }}
                    onClose={() => {
                        setSaving(false);
                    }}
                />
            )}
        </div>
    );
}
