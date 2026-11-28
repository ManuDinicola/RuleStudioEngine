import { useQuery } from '@tanstack/react-query';
import { ArrowLeftIcon } from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link, useParams } from 'react-router';
import type { components } from '@/api/schema';
import { toFormula } from '@/canvas/formula';
import { GraphView } from '@/canvas/GraphView';
import { positioned } from '@/canvas/layout';
import { useCatalog } from '@/catalog/queries';
import { Formula } from '@/components/Formula';
import { Loading } from '@/components/Loading';
import { PageHeader } from '@/components/PageHeader';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { NotFoundPage } from '@/pages/NotFoundPage';
import { strings } from '@/strings';
import { ExportButton } from './ExportButton';
import { useRuleSet, versionQuery } from './queries';

const text = strings.versionPage;

/** One published or retired version, read only: its diagram, its formula and who published it. */
export function VersionPage() {
    const { id = '', version = '' } = useParams();
    return /^[1-9]\d{0,8}$/.test(version) ? (
        <Version key={`${id}/${version}`} ruleSetId={id} number={Number(version)} />
    ) : (
        <NotFoundPage />
    );
}

function Version({ ruleSetId, number }: { ruleSetId: string; number: number }) {
    const ruleSet = useRuleSet(ruleSetId);
    const version = useQuery(versionQuery(ruleSetId, number));
    const stored = version.data?.graph;
    const graph = useMemo(() => stored && positioned(stored), [stored]);
    const { catalog, error: catalogError } = useCatalog(stored);
    const [exportError, setExportError] = useState<Error | null>(null);
    const summary = ruleSet.data?.versions.find((known) => known.version === number);
    const title = ruleSet.data?.name ?? ruleSetId;

    return (
        <div className="space-y-4">
            <PageHeader
                title={strings.pages.ruleSetVersion(ruleSetId, String(number))}
                subtitle={title}
            >
                <Button asChild variant="outline" size="sm">
                    <Link to={`/rule-sets/${ruleSetId}/history`}>
                        <ArrowLeftIcon aria-hidden="true" />
                        {text.back}
                    </Link>
                </Button>
                <ExportButton ruleSetId={ruleSetId} version={number} onError={setExportError} />
            </PageHeader>
            {exportError && (
                <ProblemAlert title={strings.lifecycle.exportFailed(number)} error={exportError} />
            )}
            {version.error && (
                <ProblemAlert
                    title={text.loadFailed}
                    error={version.error}
                    onRetry={() => void version.refetch()}
                />
            )}
            {catalogError && (
                <ProblemAlert title={strings.ruleSet.catalogFailed} error={catalogError} />
            )}
            {version.isPending && <Loading />}
            {version.data && graph && (
                <>
                    <Details version={version.data} broken={summary?.broken === true} />
                    <div className="overflow-hidden rounded-lg border bg-background shadow-xs">
                        <div className="h-[32rem]">
                            <GraphView graph={graph} catalog={catalog} title={title} readOnly />
                        </div>
                        <Formula text={toFormula(graph, catalog)} />
                    </div>
                </>
            )}
        </div>
    );
}

function Details({
    version,
    broken,
}: {
    version: components['schemas']['VersionDetailResponse'];
    broken: boolean;
}) {
    const when = (user: string, at: string | null | undefined) =>
        at ? `${user}, ${strings.format.dateTime(at)}` : user;
    return (
        <div className="space-y-2 text-sm">
            <div className="flex flex-wrap gap-1.5">
                <Badge variant={version.status === 'Published' ? 'secondary' : 'outline'}>
                    {version.status === 'Published'
                        ? strings.history.published
                        : strings.history.retired}
                </Badge>
                {broken && <Badge variant="destructive">{strings.history.broken}</Badge>}
            </div>
            <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1">
                <dt className="text-muted-foreground">{text.publishedBy}</dt>
                <dd>{when(version.publishedBy, version.publishedAt)}</dd>
                {version.retiredBy && (
                    <>
                        <dt className="text-muted-foreground">{text.retiredBy}</dt>
                        <dd>{when(version.retiredBy, version.retiredAt)}</dd>
                    </>
                )}
                <dt className="text-muted-foreground">{text.comment}</dt>
                <dd className="break-words">{version.comment}</dd>
            </dl>
        </div>
    );
}
