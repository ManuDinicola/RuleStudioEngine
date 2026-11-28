import { Handle, Position } from '@xyflow/react';
import type { ReactNode } from 'react';
import { cn } from '@/lib/utils';
import { strings } from '@/strings';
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
    errors,
    className,
    children,
}: {
    input?: boolean;
    output?: boolean;
    selected?: boolean;
    result?: Overlay[string];
    errors?: string[];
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
            {errors && (
                <span
                    data-node-error
                    title={errors.join('\n')}
                    className="absolute -top-2.5 -right-2.5 flex size-5 items-center justify-center rounded-full border-2 border-white bg-red-700 text-xs font-bold text-white"
                >
                    <span aria-hidden="true">!</span>
                    <span className="sr-only">{strings.canvas.hasErrors(errors.join(' '))}</span>
                </span>
            )}
            {output && <Handle type="source" position={Position.Right} className={handle} />}
        </div>
    );
}
