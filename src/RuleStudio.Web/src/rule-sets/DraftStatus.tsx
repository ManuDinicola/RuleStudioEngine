import type { components } from '@/api/schema';
import { Badge } from '@/components/ui/badge';
import { strings } from '@/strings';

type Schemas = components['schemas'];

const text = strings.ruleSet;

/** What is shown: the draft or the active version, who saved it last, and whether the rule set is archived. */
export function DraftStatus({
    ruleSet,
    draft,
}: {
    ruleSet: Pick<Schemas['RuleSetDetailResponse'], 'activeVersion' | 'archived'>;
    draft: Schemas['DraftResponse'];
}) {
    return (
        <>
            <Badge variant={draft.exists ? 'default' : 'secondary'}>
                {draft.exists
                    ? text.draft(draft.basedOnVersion)
                    : text.noDraft(ruleSet.activeVersion)}
            </Badge>
            {draft.updatedAt !== null && (
                <span className="text-muted-foreground">
                    {text.savedBy(draft.updatedBy ?? '')}{' '}
                    <time dateTime={draft.updatedAt}>
                        {strings.format.dateTime(draft.updatedAt)}
                    </time>
                </span>
            )}
            {ruleSet.archived && <Badge variant="outline">{text.archived}</Badge>}
        </>
    );
}
