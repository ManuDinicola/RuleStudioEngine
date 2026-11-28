import type { NodeProps } from '@xyflow/react';
import { strings } from '@/strings';
import type { CanvasNode } from '../flow';
import { clauseSummary } from '../values';
import { NodeFrame } from './NodeFrame';
import { RuleCard } from './RuleCard';

export function ConditionNode({ data, selected }: NodeProps<CanvasNode>) {
    const { node, condition, result, update } = data;
    return (
        <NodeFrame
            selected={selected}
            result={result}
            errors={data.errors}
            className="rounded-lg border-l-4 border-sky-300 border-l-sky-600 bg-sky-50"
        >
            <RuleCard
                badge={strings.canvas.conditionBadge}
                badgeClass="bg-sky-700"
                name={condition?.name ?? node.condition?.id ?? ''}
                aside={
                    <span className="text-xs text-muted-foreground">
                        {strings.ruleSets.version(node.condition?.version ?? 0)}
                    </span>
                }
                detail={condition ? clauseSummary(condition) : (node.condition?.id ?? '')}
            />
            {update && (
                <div className="absolute right-3 -bottom-3 flex items-center gap-2 rounded-full border border-amber-600 bg-amber-50 px-2.5 py-0.5 text-[11px] whitespace-nowrap text-amber-900 shadow-sm">
                    {strings.canvas.available(update.version)}
                    <button
                        type="button"
                        // Pressing the button neither drags the diagram nor selects the node.
                        className="nodrag nopan cursor-pointer rounded font-bold underline outline-none focus-visible:ring-2 focus-visible:ring-ring"
                        aria-label={update.label}
                        onClick={(event) => {
                            event.stopPropagation();
                            // The button goes with the update; the node takes over the focus.
                            event.currentTarget.closest<HTMLElement>('.react-flow__node')?.focus();
                            update.apply();
                        }}
                    >
                        {strings.canvas.update}
                    </button>
                </div>
            )}
        </NodeFrame>
    );
}
