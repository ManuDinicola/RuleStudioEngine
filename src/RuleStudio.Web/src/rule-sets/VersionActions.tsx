import { DiffIcon, EyeIcon } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router';
import type { components } from '@/api/schema';
import { Button } from '@/components/ui/button';
import { useMe } from '@/shell/me';
import { strings } from '@/strings';
import { CompareDialog } from './CompareDialog';
import { ExportButton } from './ExportButton';
import { RestoreButton } from './RestoreButton';
import { RetireButton } from './RetireButton';

const text = strings.lifecycle;

/** What happened with an action on a version, which the page shows above the table. */
export type Notice = { message: string } | { title: string; error: Error } | null;

/** The actions of a row of the version history: those the user may take (SPEC 2 sections 7 and 8). */
export function VersionActions({
    ruleSet,
    version,
    onNotice,
    onRefresh,
}: {
    ruleSet: components['schemas']['RuleSetDetailResponse'];
    version: components['schemas']['RuleSetVersionResponse'];
    onNotice: (notice: Notice) => void;
    onRefresh: () => void;
}) {
    const { canEdit, canPublish } = useMe();
    const [comparing, setComparing] = useState(false);
    const number = version.version;
    return (
        <div className="flex flex-wrap justify-end gap-1">
            <Button asChild variant="ghost" size="sm">
                <Link
                    to={`/rule-sets/${ruleSet.id}/versions/${String(number)}`}
                    aria-label={text.viewLabel(number)}
                >
                    <EyeIcon aria-hidden="true" />
                    {text.view}
                </Link>
            </Button>
            <Button
                variant="ghost"
                size="sm"
                aria-label={text.compareLabel(number)}
                onClick={() => {
                    setComparing(true);
                }}
            >
                <DiffIcon aria-hidden="true" />
                {text.compare}
            </Button>
            {comparing && (
                <CompareDialog
                    ruleSetId={ruleSet.id}
                    version={number}
                    activeVersion={ruleSet.activeVersion}
                    hasDraft={ruleSet.hasDraft}
                    onClose={() => {
                        setComparing(false);
                    }}
                />
            )}
            <ExportButton
                ruleSetId={ruleSet.id}
                version={number}
                onError={(error) => {
                    onNotice({ title: text.exportFailed(number), error });
                }}
            />
            {canEdit && !ruleSet.archived && (
                <RestoreButton
                    ruleSetId={ruleSet.id}
                    version={number}
                    onError={(error) => {
                        onNotice({ title: text.restoreFailed(number), error });
                    }}
                />
            )}
            {canPublish && !ruleSet.archived && version.status === 'Published' && (
                <RetireButton
                    ruleSetId={ruleSet.id}
                    version={number}
                    versions={ruleSet.versions}
                    onOpen={() => {
                        onNotice(null);
                        onRefresh();
                    }}
                    onRetired={(message) => {
                        onNotice({ message });
                    }}
                />
            )}
        </div>
    );
}
