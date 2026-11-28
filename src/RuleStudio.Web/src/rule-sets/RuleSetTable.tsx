import { Link } from 'react-router';
import { Badge } from '@/components/ui/badge';
import {
    Table,
    TableBody,
    TableCell,
    TableHead,
    TableHeader,
    TableRow,
} from '@/components/ui/table';
import { strings } from '@/strings';
import { ArchiveRuleSetButton } from './ArchiveRuleSetButton';
import { DeleteRuleSetButton } from './DeleteRuleSetButton';
import type { RuleSetListItem } from './queries';

const text = strings.ruleSets;

export function RuleSetTable({
    ruleSets,
    schemaName,
    canEdit,
    canPublish,
}: {
    ruleSets: RuleSetListItem[];
    schemaName: (id: string) => string;
    canEdit: boolean;
    canPublish: boolean;
}) {
    return (
        <div className="overflow-hidden rounded-lg border bg-background shadow-xs">
            <Table aria-label={text.title}>
                <TableHeader className="bg-muted/50">
                    <TableRow>
                        <TableHead className="px-4">{text.columns.name}</TableHead>
                        <TableHead className="px-4">{text.columns.contextSchema}</TableHead>
                        <TableHead className="px-4">{text.columns.activeVersion}</TableHead>
                        <TableHead className="px-4">{text.columns.draft}</TableHead>
                        <TableHead className="px-4">{text.columns.lastPublished}</TableHead>
                        {(canEdit || canPublish) && (
                            <TableHead className="w-0 px-4">
                                <span className="sr-only">{text.columns.actions}</span>
                            </TableHead>
                        )}
                    </TableRow>
                </TableHeader>
                <TableBody>
                    {ruleSets.map((ruleSet) => (
                        <TableRow key={ruleSet.id}>
                            <th scope="row" className="px-4 py-3 text-left font-normal">
                                <Link
                                    to={`/rule-sets/${ruleSet.id}`}
                                    className="rounded-sm font-medium underline-offset-4 hover:underline"
                                >
                                    {ruleSet.name}
                                </Link>
                                <div className="font-mono text-xs text-muted-foreground">
                                    {ruleSet.id}
                                </div>
                            </th>
                            <TableCell className="px-4 py-3">
                                {schemaName(ruleSet.contextSchema)}
                            </TableCell>
                            <TableCell className="px-4 py-3">
                                <ActiveVersion ruleSet={ruleSet} />
                            </TableCell>
                            <TableCell className="px-4 py-3">
                                {ruleSet.hasDraft ? (
                                    <By
                                        who={text.editedBy(ruleSet.draftUpdatedBy ?? '')}
                                        at={ruleSet.draftUpdatedAt}
                                    />
                                ) : (
                                    <span className="text-muted-foreground">{text.noDraft}</span>
                                )}
                            </TableCell>
                            <TableCell className="px-4 py-3">
                                {ruleSet.lastPublishedBy === null ? (
                                    <span className="text-muted-foreground">
                                        {strings.common.none}
                                    </span>
                                ) : (
                                    <By
                                        who={ruleSet.lastPublishedBy}
                                        at={ruleSet.lastPublishedAt}
                                    />
                                )}
                            </TableCell>
                            {(canEdit || canPublish) && (
                                <TableCell className="px-4 py-3 text-right">
                                    {canEdit &&
                                        ruleSet.lastPublishedAt === null &&
                                        !ruleSet.archived && (
                                            <DeleteRuleSetButton ruleSet={ruleSet} />
                                        )}
                                    {canPublish && !ruleSet.archived && (
                                        <ArchiveRuleSetButton ruleSet={ruleSet} />
                                    )}
                                </TableCell>
                            )}
                        </TableRow>
                    ))}
                </TableBody>
            </Table>
        </div>
    );
}

function ActiveVersion({ ruleSet }: { ruleSet: RuleSetListItem }) {
    if (ruleSet.activeVersion !== null) {
        return <Badge variant="secondary">{text.version(ruleSet.activeVersion)}</Badge>;
    }
    // Published before with every version retired is not the same as never published.
    return (
        <span className="text-muted-foreground">
            {ruleSet.lastPublishedAt === null ? text.notPublished : text.noActiveVersion}
        </span>
    );
}

function By({ who, at }: { who: string; at: string | null }) {
    return (
        <>
            <div>{who}</div>
            {at !== null && (
                <time dateTime={at} className="text-xs text-muted-foreground">
                    {strings.format.dateTime(at)}
                </time>
            )}
        </>
    );
}
