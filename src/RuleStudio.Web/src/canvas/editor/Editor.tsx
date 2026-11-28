import {
    MiniMap,
    Panel,
    ReactFlowProvider,
    useReactFlow,
    type EdgeChange,
    type NodeChange,
    type OnConnectStart,
} from '@xyflow/react';
import { LayoutDashboardIcon, Redo2Icon, Undo2Icon } from 'lucide-react';
import { useRef, useState, type ReactNode } from 'react';
import { useStore } from 'zustand';
import type { CanvasEdge, CanvasNode } from '@/canvas/flow';
import { toFormula } from '@/canvas/formula';
import { GraphView } from '@/canvas/GraphView';
import { autoLayout } from '@/canvas/layout';
import type { Graph, GraphNode } from '@/canvas/types';
import { useCatalog, useCodeRules, useConditionList } from '@/catalog/queries';
import { Formula } from '@/components/Formula';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import { decorate, invalidTargets, type Connecting, type Sizes } from './decorate';
import { nodeNames } from './node-names';
import { Palette } from './Palette';
import { dragType, paletteItems, type PaletteItem } from './palette-items';
import { centredAt, freePosition } from './placement';
import { PropertiesPanel } from './properties/PropertiesPanel';
import { canConnect } from './rules';
import { useShortcuts } from './shortcuts';
import { createEditorStore, type EditorStore } from './store';

const text = strings.editor;

const minimapColors: Record<string, string> = {
    decision: '#047857',
    gate: '#334155',
    condition: '#7dd3fc',
    codeRule: '#c4b5fd',
};

interface Props {
    /** The graph the editor starts with, positioned. Later values are ignored: the editor keeps its own. */
    initialGraph: Graph;
    title: string;
    /** What the toolbar says about the draft. */
    status: ReactNode;
}

/**
 * The canvas editor: palette, diagram, properties and toolbar around one editor store. Nothing is saved from here yet.
 */
export function Editor(props: Props) {
    const [store] = useState(() => createEditorStore(props.initialGraph));
    return (
        <ReactFlowProvider>
            <Workspace {...props} store={store} />
        </ReactFlowProvider>
    );
}

/** The selected ids after React Flow's changes. */
function selected(ids: string[], changes: readonly (NodeChange | EdgeChange)[]): string[] {
    const next = new Set(ids);
    for (const change of changes) {
        if (change.type === 'select') {
            if (change.selected) {
                next.add(change.id);
            } else {
                next.delete(change.id);
            }
        }
    }
    return [...next];
}

function Workspace({ title, status, store }: Props & { store: EditorStore }) {
    const graph = useStore(store, (state) => state.graph);
    const selection = useStore(store, (state) => state.selection);
    const dirty = useStore(store, (state) => state.dirty);
    const canUndo = useStore(store, (state) => state.past.length > 0 || state.dragStart !== null);
    const canRedo = useStore(store, (state) => state.future.length > 0);

    const codeRules = useCodeRules();
    const conditions = useConditionList(graph.contextSchema);
    const used = useCatalog(graph);
    const offered = (conditions.data ?? []).map((item) => ({
        ...item,
        version: item.latestVersion,
    }));
    // The list knows the latest version of each condition, so a node that was just added shows at once.
    const catalog = {
        codeRules: used.catalog.codeRules,
        conditions: [...used.catalog.conditions, ...offered],
    };
    const items = paletteItems(offered, codeRules.data ?? [], graph.contextSchema);
    const catalogError = used.error ?? conditions.error;

    const flow = useReactFlow<CanvasNode, CanvasEdge>();
    const canvas = useRef<HTMLDivElement>(null);
    const properties = useRef<HTMLElement>(null);
    const names = nodeNames(graph, catalog);
    const [sizes, setSizes] = useState<Sizes>({});
    const [connecting, setConnecting] = useState<Connecting | null>(null);
    const [announcement, setAnnouncement] = useState('');
    const greyed = connecting ? invalidTargets(graph, connecting) : new Set<string>();

    useShortcuts(store);

    function add(item: PaletteItem, position: GraphNode['position']) {
        const state = store.getState();
        state.select([state.addNode({ ...item.node, position })]);
        setAnnouncement(text.added(item.label));
    }

    /** Adds in the middle of what the canvas shows. */
    function addInView(item: PaletteItem) {
        const bounds = canvas.current?.getBoundingClientRect();
        if (!bounds) {
            return;
        }
        const middle = flow.screenToFlowPosition({
            x: bounds.left + bounds.width / 2,
            y: bounds.top + bounds.height / 2,
        });
        add(item, freePosition(store.getState().graph, item.node, middle));
    }

    function onNodesChange(changes: NodeChange<CanvasNode>[]) {
        const positions: Record<string, GraphNode['position']> = {};
        const measured: Sizes = {};
        let moved = false;
        let dragging = false;
        for (const change of changes) {
            if (change.type === 'position') {
                // The change that ends a drag may come without a position.
                moved = true;
                dragging ||= change.dragging === true;
                if (change.position) {
                    positions[change.id] = change.position;
                }
            } else if (change.type === 'dimensions' && change.dimensions) {
                measured[change.id] = change.dimensions;
            }
        }
        if (Object.keys(measured).length > 0) {
            setSizes((known) => ({ ...known, ...measured }));
        }
        if (moved) {
            store.getState().moveNodes(positions, dragging);
        }
        if (changes.some((change) => change.type === 'select')) {
            const { nodeIds, edgeIds } = store.getState().selection;
            store.getState().select(selected(nodeIds, changes), edgeIds);
        }
    }

    function onEdgesChange(changes: EdgeChange<CanvasEdge>[]) {
        if (changes.some((change) => change.type === 'select')) {
            const { nodeIds, edgeIds } = store.getState().selection;
            store.getState().select(nodeIds, selected(edgeIds, changes));
        }
    }

    const startConnecting: OnConnectStart = (_, { nodeId, handleType }) => {
        if (nodeId && handleType) {
            setConnecting({ nodeId, handleType });
        }
    };
    const stopConnecting = () => {
        setConnecting(null);
    };

    function arrange() {
        const arranged = autoLayout(store.getState().graph);
        store
            .getState()
            .moveNodes(Object.fromEntries(arranged.nodes.map((node) => [node.id, node.position])));
        // After the new positions are drawn.
        requestAnimationFrame(() => {
            void flow.fitView({ padding: 0.1, maxZoom: 1, duration: 200 });
        });
    }

    return (
        <div className="space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-3">
                <div className="flex flex-wrap items-center gap-2 text-sm">
                    {status}
                    {dirty && (
                        <Badge variant="outline" className="border-amber-600 text-amber-800">
                            {text.unsaved}
                        </Badge>
                    )}
                </div>
                <div role="toolbar" aria-label={text.toolbar} className="flex gap-2">
                    <Button
                        variant="outline"
                        size="sm"
                        title={text.undoKeys}
                        disabled={!canUndo}
                        onClick={() => {
                            store.getState().undo();
                        }}
                    >
                        <Undo2Icon aria-hidden="true" />
                        {text.undo}
                    </Button>
                    <Button
                        variant="outline"
                        size="sm"
                        title={text.redoKeys}
                        disabled={!canRedo}
                        onClick={() => {
                            store.getState().redo();
                        }}
                    >
                        <Redo2Icon aria-hidden="true" />
                        {text.redo}
                    </Button>
                    <Button variant="outline" size="sm" onClick={arrange}>
                        <LayoutDashboardIcon aria-hidden="true" />
                        {text.autoLayout}
                    </Button>
                </div>
            </div>
            {catalogError && (
                <ProblemAlert title={strings.ruleSet.catalogFailed} error={catalogError} />
            )}
            <div className="overflow-hidden rounded-lg border bg-background shadow-xs">
                <div className="flex flex-col md:h-[calc(100vh-20rem)] md:min-h-[28rem] md:flex-row">
                    <Palette items={items} onAdd={addInView} />
                    <div
                        ref={canvas}
                        data-testid="canvas"
                        className="h-[30rem] min-w-0 flex-1 md:h-auto"
                        // Enter on a node that has the focus opens its properties. React Flow has selected it by now.
                        onKeyDown={(event) => {
                            const target = event.target as HTMLElement;
                            const id = target.classList.contains('react-flow__node')
                                ? target.dataset.id
                                : undefined;
                            if (event.key === 'Enter' && id) {
                                event.preventDefault();
                                store.getState().select([id]);
                                properties.current?.focus();
                            }
                        }}
                        onDragOver={(event) => {
                            if (event.dataTransfer.types.includes(dragType)) {
                                event.preventDefault();
                                event.dataTransfer.dropEffect = 'copy';
                            }
                        }}
                        onDrop={(event) => {
                            const key = event.dataTransfer.getData(dragType);
                            const item = items.find((known) => known.key === key);
                            if (item) {
                                event.preventDefault();
                                const point = flow.screenToFlowPosition({
                                    x: event.clientX,
                                    y: event.clientY,
                                });
                                add(item, centredAt(item.node, point));
                            }
                        }}
                    >
                        <GraphView
                            graph={graph}
                            catalog={catalog}
                            title={title}
                            className="[--xy-edge-stroke-selected:#2563eb] [&_.react-flow\_\_handle]:!size-3 [&_.react-flow\_\_handle.valid]:!bg-green-600 [&_.react-flow\_\_node:focus-visible]:!outline-2 [&_.react-flow\_\_node:focus-visible]:!outline-offset-4 [&_.react-flow\_\_node:focus-visible]:!outline-blue-600 [&_.react-flow\_\_node:focus-visible]:!outline-solid"
                            decorate={(drawn) => decorate(drawn, selection, sizes, greyed, names)}
                            onNodesChange={onNodesChange}
                            onEdgesChange={onEdgesChange}
                            // The shortcuts delete, so that nodes and their lines are one step to undo.
                            deleteKeyCode={null}
                            connectionRadius={36}
                            isValidConnection={({ source, target }) =>
                                canConnect(store.getState().graph, source, target)
                            }
                            onConnect={({ source, target }) => {
                                store.getState().connect(source, target);
                            }}
                            onConnectStart={startConnecting}
                            onConnectEnd={stopConnecting}
                            onClickConnectStart={startConnecting}
                            onClickConnectEnd={stopConnecting}
                        >
                            <MiniMap<CanvasNode>
                                pannable
                                zoomable
                                ariaLabel={text.minimap}
                                nodeColor={(node) => minimapColors[node.type ?? ''] ?? '#cbd5e1'}
                                style={{ width: 160, height: 110 }}
                            />
                            {graph.nodes.length === 1 && (
                                <Panel position="top-center">
                                    <p className="rounded-md border bg-background px-3 py-1.5 text-sm text-muted-foreground shadow-xs">
                                        {text.emptyHint}
                                    </p>
                                </Panel>
                            )}
                        </GraphView>
                    </div>
                    <PropertiesPanel
                        ref={properties}
                        graph={graph}
                        selection={selection}
                        catalog={catalog}
                        names={names}
                        store={store}
                    />
                </div>
                <Formula text={toFormula(graph, catalog)} />
            </div>
            <p role="status" className="sr-only">
                {announcement}
            </p>
        </div>
    );
}
