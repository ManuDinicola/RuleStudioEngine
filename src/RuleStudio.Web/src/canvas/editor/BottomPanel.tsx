import type { Graph } from '@/canvas/types';
import { Formula } from '@/components/Formula';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { strings } from '@/strings';
import { JsonPanel } from './JsonPanel';
import { ProblemsPanel } from './ProblemsPanel';
import type { Validation } from './useValidation';

const text = strings.tabs;

/** The tabs below the canvas: formula, problems and JSON (SPEC 2 section 6.1). */
export function BottomPanel({
    ruleSetId,
    graph,
    formula,
    validation,
    names,
    onShow,
    onImport,
}: {
    ruleSetId: string;
    graph: Graph;
    formula: string;
    validation: Validation;
    names: ReadonlyMap<string, string>;
    onShow: (nodeId: string) => void;
    onImport: (graph: Graph) => void;
}) {
    return (
        <Tabs defaultValue="formula" className="gap-0 border-t">
            <TabsList aria-label={text.label} className="m-2 mb-0">
                <TabsTrigger value="formula">{strings.ruleSet.formula}</TabsTrigger>
                <TabsTrigger value="problems">
                    {text.problems(validation.problems?.length)}
                </TabsTrigger>
                <TabsTrigger value="json">{text.json}</TabsTrigger>
            </TabsList>
            <TabsContent value="formula" className="[&>section]:border-t-0">
                <Formula text={formula} />
            </TabsContent>
            <TabsContent value="problems" className="max-h-64 overflow-auto px-4 py-3">
                <ProblemsPanel validation={validation} names={names} onShow={onShow} />
            </TabsContent>
            <TabsContent value="json" className="px-4 py-3">
                <JsonPanel ruleSetId={ruleSetId} graph={graph} onImport={onImport} />
            </TabsContent>
        </Tabs>
    );
}
