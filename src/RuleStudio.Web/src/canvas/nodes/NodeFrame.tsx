import { Handle, Position } from '@xyflow/react';
import { CircleCheckIcon, CircleMinusIcon, CircleXIcon, TriangleAlertIcon } from 'lucide-react';
import type { ReactNode } from 'react';
import { cn } from '@/lib/utils';
import { strings } from '@/strings';
import type { Overlay } from '../types';

const outcomes: Record<string, string> = {
    Satisfied: 'ring-[3px] ring-green-600',
    NotSatisfied: 'ring-[3px] ring-red-600',
    // Full again under the pointer or with the focus, so that the reason can be read.
    Skipped:
        '!border-2 !border-dashed !border-neutral-400 opacity-60 grayscale hover:opacity-100 [.react-flow\\_\\_node:focus_&]:opacity-100',
    Error: 'ring-[3px] ring-amber-500',
};

// An outcome is told by an icon and a text too, not by its colour alone.
const marks: Partial<Record<string, { icon: typeof CircleXIcon; className: string }>> = {
    Satisfied: { icon: CircleCheckIcon, className: 'border-green-700 text-green-800' },
    NotSatisfied: { icon: CircleXIcon, className: 'border-red-700 text-red-800' },
    Skipped: { icon: CircleMinusIcon, className: 'border-neutral-500 text-neutral-700' },
    Error: { icon: TriangleAlertIcon, className: 'border-amber-600 text-amber-900' },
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
    const mark = result && marks[result.result];
    return (
        <div
            data-result={result?.result}
            className={cn(
                'group size-full border shadow-sm',
                className,
                selected && 'outline-2 outline-offset-2 outline-ring',
                result && outcomes[result.result],
            )}
        >
            {input && <Handle type="target" position={Position.Left} className={handle} />}
            {children}
            {result && mark && (
                <span
                    className={cn(
                        'absolute -top-2.5 left-2 flex items-center gap-1 rounded-full border bg-white px-1.5 text-[10px] leading-4 font-semibold tracking-normal whitespace-nowrap normal-case',
                        mark.className,
                    )}
                >
                    <mark.icon aria-hidden="true" className="size-3" />
                    {strings.testRun.outcomes[result.result]}
                </span>
            )}
            {result?.reason && (
                // Shown under the pointer, and when the keyboard focus is on the node.
                <span
                    role="tooltip"
                    className="absolute top-full left-1/2 z-10 mt-2 hidden w-max max-w-72 -translate-x-1/2 rounded-md bg-slate-900 px-2 py-1 text-left text-xs font-normal tracking-normal break-words whitespace-pre-wrap text-white normal-case shadow-lg group-hover:block [.react-flow\_\_node:focus_&]:block"
                >
                    {result.reason}
                </span>
            )}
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
