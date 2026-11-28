import type { ConditionInfo, GraphNode } from '@/canvas/types';
import { clauseSummary } from '@/canvas/values';
import { strings } from '@/strings';

const text = strings.properties;

/** A condition at the version the node uses. Its clauses are changed in the condition editor, not here. */
export function ConditionProperties({
    node,
    condition,
}: {
    node: GraphNode;
    condition: ConditionInfo | undefined;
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
        </>
    );
}
