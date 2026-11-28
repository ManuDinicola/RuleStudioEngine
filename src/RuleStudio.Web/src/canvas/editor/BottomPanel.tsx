import type { Graph } from '@/canvas/types';
import { Formula } from '@/components/Formula';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { strings } from '@/strings';
import { TestCasesPanel } from '@/test-cases/TestCasesPanel';
import type { TestCases } from '@/test-cases/useTestCases';
import { JsonPanel } from './JsonPanel';
import { ProblemsPanel } from './ProblemsPanel';
import { TestRunPanel } from './test-run/TestRunPanel';
import type { TestRun } from './test-run/useTestRun';
import type { Validation } from './useValidation';

const text = strings.tabs;

/** The tabs below the canvas: formula, problems, test run, test cases and JSON (SPEC 2 section 6.1). */
export function BottomPanel({
    ruleSetId,
    graph,
    formula,
    validation,
    names,
    onShow,
    onImport,
    testRun,
    testCases,
    unsaved,
}: {
    ruleSetId: string;
    graph: Graph;
    formula: string;
    validation: Validation;
    names: ReadonlyMap<string, string>;
    onShow: (nodeId: string) => void;
    onImport: (graph: Graph) => void;
    testRun: TestRun;
    testCases: TestCases;
    unsaved: boolean;
}) {
    return (
        <Tabs defaultValue="formula" className="gap-0 border-t">
            <TabsList aria-label={text.label} className="m-2 mb-0">
                <TabsTrigger value="formula">{strings.ruleSet.formula}</TabsTrigger>
                <TabsTrigger value="problems">
                    {text.problems(validation.problems?.length)}
                </TabsTrigger>
                <TabsTrigger value="testRun">{text.testRun}</TabsTrigger>
                <TabsTrigger value="testCases">
                    {text.testCases(testCases.cases?.length)}
                </TabsTrigger>
                <TabsTrigger value="json">{text.json}</TabsTrigger>
            </TabsList>
            <TabsContent value="formula" className="[&>section]:border-t-0">
                <Formula text={formula} />
            </TabsContent>
            <TabsContent value="problems" className="max-h-64 overflow-auto px-4 py-3">
                <ProblemsPanel validation={validation} names={names} onShow={onShow} />
            </TabsContent>
            <TabsContent value="testRun" className="max-h-96 overflow-auto px-4 py-3">
                <TestRunPanel
                    ruleSetId={ruleSetId}
                    testRun={testRun}
                    names={names}
                    onShow={onShow}
                    canSave
                />
            </TabsContent>
            <TabsContent value="testCases" className="max-h-96 overflow-auto px-4 py-3">
                <TestCasesPanel
                    ruleSetId={ruleSetId}
                    contextSchema={graph.contextSchema}
                    testCases={testCases}
                    unsaved={unsaved}
                    canEdit
                />
            </TabsContent>
            <TabsContent value="json" className="px-4 py-3">
                <JsonPanel ruleSetId={ruleSetId} graph={graph} onImport={onImport} />
            </TabsContent>
        </Tabs>
    );
}
