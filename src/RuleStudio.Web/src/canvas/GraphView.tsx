import '@xyflow/react/dist/style.css';
import { Background, Controls, ReactFlow, type ReactFlowProps } from '@xyflow/react';
import { useMemo } from 'react';
import { cn } from '@/lib/utils';
import { strings } from '@/strings';
import { toFlow, type CanvasEdge, type CanvasNode } from './flow';
import { edgeTypes, nodeTypes } from './flow-types';
import type { Catalog, Graph, Overlay } from './types';

type Props = Omit<
    ReactFlowProps<CanvasNode, CanvasEdge>,
    'nodes' | 'edges' | 'nodeTypes' | 'edgeTypes' | 'title'
> & {
    graph: Graph;
    catalog: Catalog;
    /** The name of the rule set, which the decision shows. */
    title: string;
    readOnly?: boolean;
    overlay?: Overlay;
    /** Adds to the drawn nodes and edges, such as an editor's selection. */
    decorate?: (flow: { nodes: CanvasNode[]; edges: CanvasEdge[] }) => {
        nodes: CanvasNode[];
        edges: CanvasEdge[];
    };
};

/**
 * Draws a canvas graph as it is positioned. It fills its parent, which sets the size. An editor leaves `readOnly` out
 * and passes React Flow's handlers and further children, such as a minimap.
 */
export function GraphView({
    graph,
    catalog,
    title,
    readOnly = false,
    overlay,
    decorate,
    className,
    children,
    ...flow
}: Props) {
    const drawn = useMemo(
        () => toFlow(graph, catalog, title, overlay),
        [graph, catalog, title, overlay],
    );
    const { nodes, edges } = decorate ? decorate(drawn) : drawn;
    return (
        <ReactFlow<CanvasNode, CanvasEdge>
            aria-label={strings.canvas.label}
            className={cn(
                'bg-slate-50 [--xy-edge-stroke-width:1.5] [--xy-edge-stroke:#94a3b8]',
                // The reason of a test result lies above the other nodes.
                overlay &&
                    '[&_.react-flow\\_\\_node:focus]:!z-[2000] [&_.react-flow\\_\\_node:hover]:!z-[2000]',
                className,
            )}
            nodes={nodes}
            edges={edges}
            nodeTypes={nodeTypes}
            edgeTypes={edgeTypes}
            fitView
            fitViewOptions={{ padding: 0.1, maxZoom: 1 }}
            minZoom={0.1}
            nodesDraggable={!readOnly}
            nodesConnectable={!readOnly}
            elementsSelectable={!readOnly}
            edgesFocusable={!readOnly}
            deleteKeyCode={readOnly ? null : 'Delete'}
            // A plain wheel scrolls the page past a read-only diagram; Ctrl + wheel and the buttons zoom.
            zoomOnScroll={!readOnly}
            preventScrolling={!readOnly}
            {...flow}
        >
            <Background gap={20} />
            <Controls showInteractive={false} />
            {children}
        </ReactFlow>
    );
}
