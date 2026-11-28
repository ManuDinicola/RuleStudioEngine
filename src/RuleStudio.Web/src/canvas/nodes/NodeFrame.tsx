import { Handle, Position } from '@xyflow/react';
import type { ReactNode } from 'react';
import { cn } from '@/lib/utils';
import type { Overlay } from '../types';

const outcomes: Record<string, string> = {
    Satisfied: 'ring-[3px] ring-green-600',
    NotSatisfied: 'ring-[3px] ring-red-600',
    Skipped: 'border-dashed !border-neutral-400 opacity-60 grayscale',
    Error: 'ring-[3px] ring-amber-500',
};

const handle = '!size-2.5 !border-2 !border-white !bg-slate-400';

/** What every node has: its size, its handles, the selection ring and the outcome of a test run. */
export function NodeFrame({
    input = false,
    output = true,
    selected,
    result,
    className,
    children,
}: {
    input?: boolean;
    output?: boolean;
    selected?: boolean;
    result?: Overlay[string];
    className?: string;
    children: ReactNode;
}) {
    return (
        <div
            data-result={result?.result}
            title={result?.reason ?? undefined}
            className={cn(
                'size-full border shadow-sm',
                className,
                selected && 'outline-2 outline-offset-2 outline-ring',
                result && outcomes[result.result],
            )}
        >
            {input && <Handle type="target" position={Position.Left} className={handle} />}
            {children}
            {output && <Handle type="source" position={Position.Right} className={handle} />}
        </div>
    );
}
