import type { ConditionInfo, GraphNode } from '@/canvas/types';
import { clauseSummary } from '@/canvas/values';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';

const text = strings.properties;

/**
 * A condition at the version the node uses. Its clauses are changed in the condition editor, which this opens, not
 * here.
 */
export function ConditionProperties({
    node,
    condition,
    newer,
    onUpdate,
    onEdit,
}: {
    node: GraphNode;
    condition: ConditionInfo | undefined;
    /** The newer version the node can be updated to, if there is one. */
    newer: number | undefined;
    onUpdate: () => void;
    onEdit: () => void;
}) {
    const clauses = Array.isArray(condition?.clauses) ? (condition.clauses as unknown[]) : [];
    return (
        <>
            <dl className="space-y-2 text-sm">
                <div>
                    <dt className="text-xs text-muted-foreground">{text.id}</dt>
                    <dd className="font-mono text-xs break-all">{node.condition?.id}</dd>
                </div>
                <div>
                    <dt className="text-xs text-muted-foreground">{text.version}</dt>
                    <dd>{strings.ruleSets.version(node.condition?.version ?? 0)}</dd>
                </div>
            </dl>
            {condition && (
                <div className="space-y-1">
                    <h4 className="text-sm font-semibold">
                        {condition.match === 'any' ? text.anyClause : text.allClauses}
                    </h4>
                    <ul className="space-y-1 font-mono text-xs">
                        {clauses.map((clause, index) => (
                            <li
                                key={index}
                                className="rounded border bg-muted px-2 py-1 break-words"
                            >
                                {clauseSummary({ ...condition, clauses: [clause] })}
                            </li>
                        ))}
                    </ul>
                </div>
            )}
            <div className="flex flex-wrap gap-2">
                <Button variant="outline" size="sm" onClick={onEdit}>
                    {text.editCondition}
                </Button>
                {newer !== undefined && (
                    <Button size="sm" onClick={onUpdate}>
                        {text.updateTo(newer)}
                    </Button>
                )}
            </div>
        </>
    );
}
