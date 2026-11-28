import type { Graph } from '@/canvas/types';
import { Button } from '@/components/ui/button';
import { downloadJson } from '@/lib/download';
import { strings } from '@/strings';
import { ImportGraphDialog } from './ImportGraphDialog';

const text = strings.json;

/** The canvas graph as JSON, read-only, with its export and the import that replaces it. */
export function JsonPanel({
    ruleSetId,
    graph,
    onImport,
}: {
    ruleSetId: string;
    graph: Graph;
    onImport: (graph: Graph) => void;
}) {
    return (
        <div className="space-y-2">
            <div className="flex gap-2">
                <Button
                    variant="outline"
                    size="sm"
                    onClick={() => {
                        downloadJson(`${ruleSetId}-graph.json`, graph);
                    }}
                >
                    {text.export}
                </Button>
                <ImportGraphDialog contextSchema={graph.contextSchema} onImport={onImport} />
            </div>
            <pre
                role="region"
                aria-label={text.region}
                // A region that scrolls must be reachable with the keyboard.
                tabIndex={0}
                className="max-h-64 overflow-auto rounded-md border bg-muted/40 p-3 font-mono text-xs"
            >
                {JSON.stringify(graph, null, 2)}
            </pre>
        </div>
    );
}
