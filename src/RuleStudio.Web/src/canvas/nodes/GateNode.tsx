import type { NodeProps } from '@xyflow/react';
import type { CanvasNode } from '../flow';
import { NodeFrame } from './NodeFrame';

export function GateNode({ data, selected }: NodeProps<CanvasNode>) {
    return (
        <NodeFrame
            input
            selected={selected}
            result={data.result}
            errors={data.errors}
            className="flex items-center justify-center rounded-full border-slate-800 bg-slate-700 text-sm font-bold tracking-wide text-white"
        >
            {data.node.operator?.toUpperCase()}
        </NodeFrame>
    );
}
