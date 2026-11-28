import type { NodeProps } from '@xyflow/react';
import { strings } from '@/strings';
import type { CanvasNode } from '../flow';
import { clauseSummary } from '../values';
import { NodeFrame } from './NodeFrame';
import { RuleCard } from './RuleCard';

export function ConditionNode({ data, selected }: NodeProps<CanvasNode>) {
    const { node, condition, result } = data;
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
        </NodeFrame>
    );
}
