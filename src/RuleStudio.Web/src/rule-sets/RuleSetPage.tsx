import { HistoryIcon } from 'lucide-react';
import { lazy, Suspense, useMemo, useState } from 'react';
import { Link, useParams } from 'react-router';
import { positioned } from '@/canvas/layout';
import { useCatalog } from '@/catalog/queries';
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
const ReadOnlyRuleSet = lazy(async () => ({
    default: (await import('@/canvas/ReadOnlyRuleSet')).ReadOnlyRuleSet,
}));

const text = strings.ruleSet;

/**
 * The draft of a rule set, or its active version when there is none. Who may edit gets the canvas editor; Viewers, and
 * everyone when the rule set is archived, get a read-only diagram with its formula and tests.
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
    // Of the rule set whose editor has unsaved changes. A read in the background can find that someone else archived
    // it: the editor then stays until nothing would be lost.
    const [unsaved, setUnsaved] = useState<string | null>(null);
    const archived = ruleSet.data?.archived === true;
    const editable = canEdit && ruleSet.data !== undefined && (!archived || unsaved === id);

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
                            archived={archived}
                            onUnsaved={(dirty) => {
                                setUnsaved(dirty ? id : null);
                            }}
                        />
                    </Suspense>
                ) : (
                    <>
                        <div className="flex flex-wrap items-center gap-2 text-sm">
                            <DraftStatus ruleSet={ruleSet.data} draft={draft.data} />
                        </div>
                        <Suspense fallback={<Loading />}>
                            <ReadOnlyRuleSet
                                key={id}
                                ruleSetId={id}
                                graph={graph}
                                catalog={catalog}
                                title={ruleSet.data.name}
                            />
                        </Suspense>
                    </>
                )
            ) : (
                !error && <Loading />
            )}
        </div>
    );
}
