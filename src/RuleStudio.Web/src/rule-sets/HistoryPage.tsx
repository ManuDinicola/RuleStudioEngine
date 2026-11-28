import { ArrowLeftIcon } from 'lucide-react';
import { useState } from 'react';
import { Link, useParams } from 'react-router';
import { Loading } from '@/components/Loading';
import { PageHeader } from '@/components/PageHeader';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import {
    Table,
    TableBody,
    TableCell,
    TableHead,
    TableHeader,
    TableRow,
} from '@/components/ui/table';
import { strings } from '@/strings';
import { useRuleSet } from './queries';
import { VersionActions, type Notice } from './VersionActions';

const text = strings.history;

/** The published versions of a rule set, newest first as the host sends them. */
export function HistoryPage() {
    const { id = '' } = useParams();
    const ruleSet = useRuleSet(id);
    const versions = ruleSet.data?.versions;
    const [notice, setNotice] = useState<Notice>(null);
    return (
        <div className="space-y-6">
            <PageHeader
                title={strings.pages.history}
                subtitle={ruleSet.data?.name ?? strings.pages.ruleSet(id)}
            >
                <Button asChild variant="outline" size="sm">
                    <Link to={`/rule-sets/${id}`}>
                        <ArrowLeftIcon aria-hidden="true" />
                        {text.back}
                    </Link>
                </Button>
            </PageHeader>
            {ruleSet.error && (
                <ProblemAlert
                    title={text.loadFailed}
                    error={ruleSet.error}
                    onRetry={() => void ruleSet.refetch()}
                />
            )}
            {notice && 'error' in notice && (
                <ProblemAlert title={notice.title} error={notice.error} />
            )}
            <p role="status" className="text-sm font-medium empty:hidden">
                {notice && 'message' in notice ? notice.message : ''}
            </p>
            {ruleSet.isPending && <Loading />}
            {versions?.length === 0 && (
                <p className="rounded-lg border border-dashed bg-background px-6 py-12 text-center text-sm text-muted-foreground">
                    {text.empty}
                </p>
            )}
            {versions && versions.length > 0 && (
                <div className="overflow-hidden rounded-lg border bg-background shadow-xs">
                    <Table aria-label={strings.pages.history}>
                        <TableHeader className="bg-muted/50">
                            <TableRow>
                                <TableHead className="px-4">{text.columns.version}</TableHead>
                                <TableHead className="px-4">{text.columns.status}</TableHead>
                                <TableHead className="px-4">{text.columns.published}</TableHead>
                                <TableHead className="px-4">{text.columns.comment}</TableHead>
                                <TableHead className="px-4">
                                    <span className="sr-only">{text.columns.actions}</span>
                                </TableHead>
                            </TableRow>
                        </TableHeader>
                        <TableBody>
                            {versions.map((version) => (
                                <TableRow key={version.version}>
                                    <th scope="row" className="px-4 py-3 text-left font-medium">
                                        {strings.ruleSets.version(version.version)}
                                    </th>
                                    <TableCell className="px-4 py-3">
                                        <div className="flex flex-wrap gap-1.5">
                                            <Badge
                                                variant={
                                                    version.status === 'Published'
                                                        ? 'secondary'
                                                        : 'outline'
                                                }
                                            >
                                                {version.status === 'Published'
                                                    ? text.published
                                                    : text.retired}
                                            </Badge>
                                            {version.version === ruleSet.data?.activeVersion && (
                                                <Badge>{text.active}</Badge>
                                            )}
                                            {version.broken && (
                                                <Badge variant="destructive">{text.broken}</Badge>
                                            )}
                                        </div>
                                    </TableCell>
                                    <TableCell className="px-4 py-3">
                                        <div>{version.publishedBy}</div>
                                        <time
                                            dateTime={version.publishedAt}
                                            className="text-xs text-muted-foreground"
                                        >
                                            {strings.format.dateTime(version.publishedAt)}
                                        </time>
                                    </TableCell>
                                    <TableCell className="px-4 py-3 whitespace-normal">
                                        {version.comment}
                                    </TableCell>
                                    <TableCell className="px-4 py-3">
                                        {ruleSet.data && (
                                            <VersionActions
                                                ruleSet={ruleSet.data}
                                                version={version}
                                                onNotice={setNotice}
                                                onRefresh={() => void ruleSet.refetch()}
                                            />
                                        )}
                                    </TableCell>
                                </TableRow>
                            ))}
                        </TableBody>
                    </Table>
                </div>
            )}
        </div>
    );
}
