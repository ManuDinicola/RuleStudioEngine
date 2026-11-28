import { HistoryIcon } from 'lucide-react';
import { lazy, Suspense, useMemo } from 'react';
import { Link, useParams } from 'react-router';
import { toFormula } from '@/canvas/formula';
import { autoLayout, needsLayout } from '@/canvas/layout';
import { useCatalog } from '@/catalog/queries';
import { Loading } from '@/components/Loading';
import { PageHeader } from '@/components/PageHeader';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';
import { useDraft, useRuleSet } from './queries';

// React Flow is loaded when a diagram is first shown.
const GraphView = lazy(async () => ({ default: (await import('@/canvas/GraphView')).GraphView }));

const text = strings.ruleSet;

/** The draft of a rule set, or its active version when there is none, as a read-only diagram with its formula. */
export function RuleSetPage() {
    const { id = '' } = useParams();
    const ruleSet = useRuleSet(id);
    const draft = useDraft(id);
    const stored = draft.data?.graph;
    const graph = useMemo(
        () => (stored && needsLayout(stored) ? autoLayout(stored) : stored),
        [stored],
    );
    const { catalog, error: catalogError } = useCatalog(stored);
    const error = ruleSet.error ?? draft.error;

    return (
        <div className="space-y-4">
            <PageHeader title={ruleSet.data?.name ?? strings.pages.ruleSet(id)} subtitle={id}>
                <Button asChild variant="outline" size="sm">
                    <Link to={`/rule-sets/${id}/history`}>
                        <HistoryIcon aria-hidden="true" />
                        {strings.pages.history}
                    </Link>
                </Button>
            </PageHeader>
            {error && (
                <ProblemAlert
                    title={text.loadFailed}
                    error={error}
                    onRetry={() => {
                        void ruleSet.refetch();
                        void draft.refetch();
                    }}
                />
            )}
            {catalogError && <ProblemAlert title={text.catalogFailed} error={catalogError} />}
            {ruleSet.data && draft.data && graph ? (
                <>
                    <div className="flex flex-wrap items-center gap-2 text-sm">
                        <Badge variant={draft.data.exists ? 'default' : 'secondary'}>
                            {draft.data.exists
                                ? text.draft(draft.data.basedOnVersion)
                                : text.noDraft(ruleSet.data.activeVersion)}
                        </Badge>
                        {draft.data.updatedAt !== null && (
                            <span className="text-muted-foreground">
                                {text.savedBy(draft.data.updatedBy ?? '')}{' '}
                                <time dateTime={draft.data.updatedAt}>
                                    {strings.format.dateTime(draft.data.updatedAt)}
                                </time>
                            </span>
                        )}
                        {ruleSet.data.archived && <Badge variant="outline">{text.archived}</Badge>}
                    </div>
                    <div className="overflow-hidden rounded-lg border bg-background shadow-xs">
                        <div className="h-[32rem]">
                            <Suspense fallback={<Loading />}>
                                <GraphView
                                    key={id}
                                    graph={graph}
                                    catalog={catalog}
                                    title={ruleSet.data.name}
                                    readOnly
                                />
                            </Suspense>
                        </div>
                        <section aria-labelledby="formula" className="space-y-1 border-t px-4 py-3">
                            <h2
                                id="formula"
                                className="text-xs font-semibold tracking-wide text-muted-foreground uppercase"
                            >
                                {text.formula}
                            </h2>
                            <p className="font-mono text-sm break-words">
                                {toFormula(graph, catalog)}
                            </p>
                        </section>
                    </div>
                </>
            ) : (
                !error && <Loading />
            )}
        </div>
    );
}
