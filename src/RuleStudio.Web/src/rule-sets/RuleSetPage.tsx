import { HistoryIcon } from 'lucide-react';
import { lazy, Suspense, useMemo } from 'react';
import { Link, useParams } from 'react-router';
import { toFormula } from '@/canvas/formula';
import { positioned } from '@/canvas/layout';
import { useCatalog } from '@/catalog/queries';
import { Formula } from '@/components/Formula';
import { Loading } from '@/components/Loading';
import { PageHeader } from '@/components/PageHeader';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import { useMe } from '@/shell/me';
import { strings } from '@/strings';
import { DraftStatus } from './DraftStatus';
import { useDraft, useRuleSet } from './queries';

// React Flow is loaded when a diagram is first shown.
const Editor = lazy(async () => ({ default: (await import('@/canvas/editor/Editor')).Editor }));
const GraphView = lazy(async () => ({ default: (await import('@/canvas/GraphView')).GraphView }));

const text = strings.ruleSet;

/**
 * The draft of a rule set, or its active version when there is none. Who may edit gets the canvas editor; Viewers, and
 * everyone when the rule set is archived, get a read-only diagram with its formula.
 */
export function RuleSetPage() {
    const { id = '' } = useParams();
    const ruleSet = useRuleSet(id);
    const draft = useDraft(id);
    const stored = draft.data?.graph;
    const graph = useMemo(() => stored && positioned(stored), [stored]);
    const { catalog, error: catalogError } = useCatalog(stored);
    const error = ruleSet.error ?? draft.error;
    const { canEdit } = useMe();
    const editable = canEdit && ruleSet.data?.archived === false;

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
            {catalogError && !editable && (
                <ProblemAlert title={text.catalogFailed} error={catalogError} />
            )}
            {ruleSet.data && draft.data && graph ? (
                editable ? (
                    <Suspense fallback={<Loading />}>
                        <Editor
                            key={id}
                            ruleSetId={id}
                            initialGraph={graph}
                            initialEtag={draft.data.etag}
                            draftExists={draft.data.exists}
                            title={ruleSet.data.name}
                            status={<DraftStatus ruleSet={ruleSet.data} draft={draft.data} />}
                        />
                    </Suspense>
                ) : (
                    <>
                        <div className="flex flex-wrap items-center gap-2 text-sm">
                            <DraftStatus ruleSet={ruleSet.data} draft={draft.data} />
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
                            <Formula text={toFormula(graph, catalog)} />
                        </div>
                    </>
                )
            ) : (
                !error && <Loading />
            )}
        </div>
    );
}
