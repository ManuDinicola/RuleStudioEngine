import { useState } from 'react';
import { Loading } from '@/components/Loading';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import { NativeSelect } from '@/components/ui/native-select';
import {
    Table,
    TableBody,
    TableCell,
    TableHead,
    TableHeader,
    TableRow,
} from '@/components/ui/table';
import { exampleContext } from '@/conditions/example-context';
import { useContextSchemas } from '@/rule-sets/queries';
import { strings } from '@/strings';
import { DeleteTestCaseButton } from './DeleteTestCaseButton';
import type { TestCase } from './queries';
import { TestCaseDialog } from './TestCaseDialog';
import type { TestCases } from './useTestCases';

const text = strings.testCases;

const decisionName = (decision: boolean) => (decision ? strings.canvas.true : strings.canvas.false);

function lastResult(result: ReturnType<TestCases['resultOf']>): string {
    if (!result) {
        return text.notRun;
    }
    if (result.passed) {
        return text.passed;
    }
    return typeof result.actual === 'boolean'
        ? text.decided(decisionName(result.actual))
        : text.failedWith(result.error);
}

/** The test cases tab: the table, Run all and, for who may edit, add, edit and delete (SPEC 2 section 7). */
export function TestCasesPanel({
    ruleSetId,
    contextSchema,
    testCases,
    canEdit,
    unsaved = false,
}: {
    ruleSetId: string;
    contextSchema: string;
    testCases: TestCases;
    canEdit: boolean;
    /** Whether the canvas has changes that Run all does not see. */
    unsaved?: boolean;
}) {
    const [open, setOpen] = useState<'new' | TestCase | null>(null);
    const schemas = useContextSchemas();
    const schema = schemas.data?.find((known) => known.id === contextSchema)?.jsonSchema;
    const { cases, summary, version } = testCases;

    return (
        <div className="space-y-3 text-sm">
            <div className="flex flex-wrap items-center gap-2">
                <label className="flex items-center gap-2">
                    {text.target}
                    <NativeSelect
                        className="w-auto"
                        value={version === undefined ? '' : String(version)}
                        disabled={testCases.running}
                        onChange={(event) => {
                            const { value } = event.target;
                            testCases.setVersion(value === '' ? undefined : Number(value));
                        }}
                    >
                        <option value="">{text.draft}</option>
                        {testCases.versions.map((known) => (
                            <option key={known.version} value={known.version}>
                                {text.version(known.version, known.status === 'Retired')}
                            </option>
                        ))}
                    </NativeSelect>
                </label>
                <Button
                    size="sm"
                    disabled={testCases.running || !cases?.length}
                    onClick={testCases.run}
                >
                    {testCases.running ? strings.testRun.running : text.runAll}
                </Button>
                {canEdit && (
                    <Button
                        variant="outline"
                        size="sm"
                        onClick={() => {
                            setOpen('new');
                        }}
                    >
                        {text.add}
                    </Button>
                )}
                <p role="status" className="font-semibold">
                    {summary && text.summary(summary.passed, summary.failed)}
                </p>
            </div>
            {unsaved && version === undefined && <p className="text-amber-800">{text.unsaved}</p>}
            {testCases.runError && (
                <ProblemAlert title={text.runFailed} error={testCases.runError} />
            )}
            {testCases.loadError ? (
                <ProblemAlert
                    title={text.loadFailed}
                    error={testCases.loadError}
                    onRetry={testCases.reload}
                />
            ) : !cases ? (
                <Loading />
            ) : cases.length === 0 ? (
                <p className="text-muted-foreground">{text.empty}</p>
            ) : (
                <Table aria-label={text.table}>
                    <TableHeader>
                        <TableRow>
                            <TableHead>{text.columns.name}</TableHead>
                            <TableHead>{text.columns.expected}</TableHead>
                            <TableHead>{text.columns.result}</TableHead>
                            {canEdit && (
                                <TableHead>
                                    <span className="sr-only">{text.columns.actions}</span>
                                </TableHead>
                            )}
                        </TableRow>
                    </TableHeader>
                    <TableBody>
                        {cases.map((testCase) => {
                            const result = testCases.resultOf(testCase);
                            return (
                                <TableRow key={testCase.id}>
                                    <th scope="row" className="p-2 text-left font-medium">
                                        {testCase.name}
                                    </th>
                                    <TableCell>{decisionName(testCase.expectedDecision)}</TableCell>
                                    <TableCell
                                        className={
                                            result === undefined
                                                ? 'text-muted-foreground'
                                                : result.passed
                                                  ? 'whitespace-normal text-green-800'
                                                  : 'whitespace-normal text-destructive'
                                        }
                                    >
                                        {lastResult(result)}
                                    </TableCell>
                                    {canEdit && (
                                        <TableCell className="text-right">
                                            <Button
                                                variant="ghost"
                                                size="sm"
                                                aria-label={text.editLabel(testCase.name)}
                                                onClick={() => {
                                                    setOpen(testCase);
                                                }}
                                            >
                                                {text.edit}
                                            </Button>
                                            <DeleteTestCaseButton
                                                ruleSetId={ruleSetId}
                                                testCase={testCase}
                                            />
                                        </TableCell>
                                    )}
                                </TableRow>
                            );
                        })}
                    </TableBody>
                </Table>
            )}
            {open !== null && (
                <TestCaseDialog
                    ruleSetId={ruleSetId}
                    caseId={open === 'new' ? undefined : open.id}
                    title={open === 'new' ? text.add : text.editTitle}
                    description={strings.testRun.saveDescription}
                    initialName={open === 'new' ? '' : open.name}
                    initialExpected={open === 'new' ? undefined : open.expectedDecision}
                    context={
                        open !== 'new'
                            ? JSON.stringify(open.context, null, 2)
                            : schema === undefined
                              ? ''
                              : JSON.stringify(exampleContext(schema), null, 2)
                    }
                    editContext={{ schema }}
                    onClose={() => {
                        setOpen(null);
                    }}
                />
            )}
        </div>
    );
}
