import { useId } from 'react';
import { canSetOutput } from '@/canvas/editor/rules';
import type { Graph } from '@/canvas/types';
import { Label } from '@/components/ui/label';
import { NativeSelect } from '@/components/ui/native-select';
import { strings } from '@/strings';

const text = strings.properties;

/** "Output connects to": the keyboard's way to draw a line. It offers the targets a line could be drawn to. */
export function OutputSelect({
    graph,
    nodeId,
    names,
    onChange,
}: {
    graph: Graph;
    nodeId: string;
    names: ReadonlyMap<string, string>;
    onChange: (target: string | null) => void;
}) {
    const id = useId();
    const current = graph.edges.find(
        (edge) => edge.source === nodeId && names.has(edge.target),
    )?.target;
    // An imported graph may have a line that could not be drawn; the list still shows it.
    const targets = graph.nodes.filter(
        (node) => node.id === current || canSetOutput(graph, nodeId, node.id),
    );
    return (
        <div className="space-y-1.5">
            <Label htmlFor={id}>{text.output}</Label>
            <NativeSelect
                id={id}
                value={current ?? ''}
                onChange={(event) => {
                    onChange(event.target.value || null);
                }}
            >
                <option value="">{text.notConnected}</option>
                {targets.map((node) => (
                    <option key={node.id} value={node.id}>
                        {names.get(node.id)}
                    </option>
                ))}
            </NativeSelect>
        </div>
    );
}
