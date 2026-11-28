import { useId } from 'react';
import type { EditorStore } from '@/canvas/editor/store';
import { inputsByTarget } from '@/canvas/inputs';
import type { Graph, GraphNode } from '@/canvas/types';
import { Label } from '@/components/ui/label';
import { NativeSelect } from '@/components/ui/native-select';
import { strings } from '@/strings';
import { InputList } from './InputList';

const text = strings.properties;

const switchable = ['and', 'or', 'xor'];

export function GateProperties({
    graph,
    node,
    names,
    store,
}: {
    graph: Graph;
    node: GraphNode;
    names: ReadonlyMap<string, string>;
    store: EditorStore;
}) {
    const id = useId();
    const inputs = (inputsByTarget(graph).get(node.id) ?? []).map((edge) => ({
        edgeId: edge.id,
        name: names.get(edge.source) ?? edge.source,
    }));
    return (
        <>
            {switchable.includes(node.operator ?? '') ? (
                <div className="space-y-1.5">
                    <Label htmlFor={id}>{text.operator}</Label>
                    <NativeSelect
                        id={id}
                        value={node.operator ?? ''}
                        onChange={(event) => {
                            store.getState().setOperator(node.id, event.target.value);
                        }}
                    >
                        {switchable.map((operator) => (
                            <option key={operator} value={operator}>
                                {operator.toUpperCase()}
                            </option>
                        ))}
                    </NativeSelect>
                </div>
            ) : (
                <p className="text-sm text-muted-foreground">{text.notGate}</p>
            )}
            <InputList
                inputs={inputs}
                onMove={(edgeId, delta) => {
                    store.getState().reorderInput(node.id, edgeId, delta);
                }}
            />
        </>
    );
}
