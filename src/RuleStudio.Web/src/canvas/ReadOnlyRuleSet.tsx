import { ReactFlowProvider, useReactFlow } from '@xyflow/react';
import { Formula } from '@/components/Formula';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { strings } from '@/strings';
import { TestCasesPanel } from '@/test-cases/TestCasesPanel';
import { useTestCases } from '@/test-cases/useTestCases';
import { nodeNames } from './editor/node-names';
import { TestRunPanel } from './editor/test-run/TestRunPanel';
import { useTestRun } from './editor/test-run/useTestRun';
import type { CanvasEdge, CanvasNode } from './flow';
import { toFormula } from './formula';
import { GraphView } from './GraphView';
import { nodeSize } from './layout';
import type { Catalog, Graph } from './types';

const text = strings.tabs;

interface Props {
    ruleSetId: string;
    /** The graph, positioned. */
    graph: Graph;
    catalog: Catalog;
    /** The name of the rule set, which the decision shows. */
    title: string;
}

/**
 * A rule set that is not edited: its diagram, its formula and its tests, which change nothing (SPEC 2 section 11 lets a
 * Viewer run them).
 */
export function ReadOnlyRuleSet(props: Props) {
    return (
        <ReactFlowProvider>
            <View {...props} />
        </ReactFlowProvider>
    );
}

function View({ ruleSetId, graph, catalog, title }: Props) {
    const testRun = useTestRun(ruleSetId, graph);
    const testCases = useTestCases(ruleSetId);
    const flow = useReactFlow<CanvasNode, CanvasEdge>();
    const names = nodeNames(graph, catalog);

    /** Moves the node to the middle of the view. */
    function show(nodeId: string) {
        const node = graph.nodes.find((known) => known.id === nodeId);
        if (node) {
            const { width, height } = nodeSize(node);
            void flow.setCenter(node.position.x + width / 2, node.position.y + height / 2, {
                zoom: flow.getZoom(),
                duration: 200,
            });
        }
    }

    return (
        <div className="overflow-hidden rounded-lg border bg-background shadow-xs">
            <div className="h-[32rem]">
                <GraphView
                    graph={graph}
                    catalog={catalog}
                    title={title}
                    overlay={testRun.overlay}
                    // Without a handler, React Flow lets no pointer reach a read-only node, and so no reason shows.
                    onNodeMouseEnter={() => undefined}
                    readOnly
                />
            </div>
            <Tabs defaultValue="formula" className="gap-0 border-t">
                <TabsList aria-label={text.label} className="m-2 mb-0">
                    <TabsTrigger value="formula">{strings.ruleSet.formula}</TabsTrigger>
                    <TabsTrigger value="testRun">{text.testRun}</TabsTrigger>
                    <TabsTrigger value="testCases">
                        {text.testCases(testCases.cases?.length)}
                    </TabsTrigger>
                </TabsList>
                <TabsContent value="formula" className="[&>section]:border-t-0">
                    <Formula text={toFormula(graph, catalog)} />
                </TabsContent>
                <TabsContent value="testRun" className="max-h-96 overflow-auto px-4 py-3">
                    <TestRunPanel
                        ruleSetId={ruleSetId}
                        testRun={testRun}
                        names={names}
                        onShow={show}
                    />
                </TabsContent>
                <TabsContent value="testCases" className="max-h-96 overflow-auto px-4 py-3">
                    <TestCasesPanel
                        ruleSetId={ruleSetId}
                        contextSchema={graph.contextSchema}
                        testCases={testCases}
                        canEdit={false}
                    />
                </TabsContent>
            </Tabs>
        </div>
    );
}
