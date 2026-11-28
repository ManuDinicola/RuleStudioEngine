import type { NodeProps } from '@xyflow/react';
import { LockIcon, TriangleAlertIcon } from 'lucide-react';
import { strings } from '@/strings';
import type { CanvasNode } from '../flow';
import { parameterSummary } from '../values';
import { NodeFrame } from './NodeFrame';
import { RuleCard } from './RuleCard';

export function CodeRuleNode({ data, selected }: NodeProps<CanvasNode>) {
    const { node, codeRule, result } = data;
    return (
        <NodeFrame
            selected={selected}
            result={result}
            errors={data.errors}
            className="rounded-lg border-l-4 border-violet-300 border-l-violet-600 bg-violet-50"
        >
            <RuleCard
                badge={strings.canvas.codeRuleBadge}
                badgeClass="bg-violet-700"
                name={codeRule?.displayName ?? node.rule ?? ''}
                aside={
                    <>
                        {codeRule?.deprecated && (
                            <span title={strings.codeRules.deprecated}>
                                <TriangleAlertIcon
                                    aria-hidden="true"
                                    className="size-3.5 text-amber-700"
                                />
                                <span className="sr-only">{strings.codeRules.deprecated}</span>
                            </span>
                        )}
                        <LockIcon
                            role="img"
                            aria-label={strings.codeRules.locked}
                            className="size-3.5 text-muted-foreground"
                        />
                    </>
                }
                detail={parameterSummary(node, codeRule) || (node.rule ?? '')}
            />
        </NodeFrame>
    );
}
