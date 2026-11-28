import { Trash2Icon } from 'lucide-react';
import type { RefObject } from 'react';
import type { EditorStore, Selection } from '@/canvas/editor/store';
import type { Catalog, Graph, GraphNode } from '@/canvas/types';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import { CodeRuleProperties } from './CodeRuleProperties';
import { ConditionProperties } from './ConditionProperties';
import { GateProperties } from './GateProperties';
import { OutputSelect } from './OutputSelect';

const text = strings.properties;

interface Props {
    graph: Graph;
    selection: Selection;
    catalog: Catalog;
    names: ReadonlyMap<string, string>;
    store: EditorStore;
    /** By node id: the newer version a condition node can be updated to. */
    newer: ReadonlyMap<string, number>;
    onUpdateCondition: (nodeId: string) => void;
    onEditCondition: (nodeId: string) => void;
}

/** The panel beside the canvas, for the one selected node (SPEC 2 section 6.4). */
export function PropertiesPanel({ ref, ...props }: Props & { ref: RefObject<HTMLElement | null> }) {
    const { graph, selection } = props;
    const [only, another] = selection.nodeIds;
    const node = another === undefined ? graph.nodes.find((known) => known.id === only) : undefined;
    return (
        <aside
            ref={ref}
            tabIndex={-1}
            aria-label={text.title}
            className="space-y-4 overflow-y-auto border-t p-3 outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset md:w-72 md:shrink-0 md:border-t-0 md:border-l"
        >
            <h2 className="text-xs font-semibold tracking-wide text-muted-foreground uppercase">
                {text.title}
            </h2>
            {node ? (
                <NodeProperties
                    // Nothing a form or list holds moves over to the next node.
                    key={node.id}
                    {...props}
                    node={node}
                    // Where the focus goes when a button is gone, such as with its node.
                    keepFocus={() => ref.current?.focus()}
                />
            ) : (
                <p className="text-sm text-muted-foreground">
                    {another === undefined ? text.nothing : text.several(selection.nodeIds.length)}
                </p>
            )}
        </aside>
    );
}

function NodeProperties({
    graph,
    catalog,
    names,
    store,
    node,
    newer,
    onUpdateCondition,
    onEditCondition,
    keepFocus,
}: Props & { node: GraphNode; keepFocus: () => void }) {
    const condition = catalog.conditions.find(
        (known) => known.id === node.condition?.id && known.version === node.condition.version,
    );
    return (
        <>
            <h3 className="text-base font-semibold break-words">{names.get(node.id)}</h3>
            {node.type === 'decision' && (
                <p className="text-sm text-muted-foreground">{text.decision}</p>
            )}
            {node.type === 'gate' && (
                <GateProperties graph={graph} node={node} names={names} store={store} />
            )}
            {node.type === 'condition' && (
                <ConditionProperties
                    node={node}
                    condition={condition}
                    newer={newer.get(node.id)}
                    onUpdate={() => {
                        keepFocus();
                        onUpdateCondition(node.id);
                    }}
                    onEdit={() => {
                        onEditCondition(node.id);
                    }}
                />
            )}
            {node.type === 'codeRule' && (
                <CodeRuleProperties
                    node={node}
                    rule={catalog.codeRules.find((rule) => rule.id === node.rule)}
                    store={store}
                />
            )}
            {node.type !== 'decision' && (
                <div className="space-y-4 border-t pt-4">
                    <OutputSelect
                        graph={graph}
                        nodeId={node.id}
                        names={names}
                        onChange={(target) => {
                            store.getState().setOutput(node.id, target);
                        }}
                    />
                    <Button
                        variant="outline"
                        size="sm"
                        className="text-destructive"
                        onClick={() => {
                            keepFocus();
                            store.getState().removeNodes([node.id]);
                        }}
                    >
                        <Trash2Icon aria-hidden="true" />
                        {text.delete}
                    </Button>
                </div>
            )}
        </>
    );
}
