import type { NodeProps } from '@xyflow/react';
import { strings } from '@/strings';
import type { CanvasNode } from '../flow';
import { NodeFrame } from './NodeFrame';

export function DecisionNode({ data, selected }: NodeProps<CanvasNode>) {
    const outcome = data.result?.result;
    return (
        <NodeFrame
            input
            output={false}
            selected={selected}
            result={data.result}
            errors={data.errors}
            className="flex flex-col items-center justify-center gap-1 rounded-xl border-2 border-emerald-800 bg-emerald-700 px-3 text-white"
        >
            <span className="text-[11px] font-medium tracking-widest uppercase">
                {strings.canvas.decision}
            </span>
            <span className="line-clamp-2 text-center text-base leading-tight font-semibold">
                {data.title}
            </span>
            {(outcome === 'Satisfied' || outcome === 'NotSatisfied') && (
                <span className="rounded bg-white px-2 text-xs font-bold text-slate-900">
                    {outcome === 'Satisfied' ? strings.canvas.true : strings.canvas.false}
                </span>
            )}
        </NodeFrame>
    );
}
