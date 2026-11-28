import { useState } from 'react';
import { Loading } from '@/components/Loading';
import { ProblemAlert } from '@/components/ProblemAlert';
import {
    Dialog,
    DialogContent,
    DialogDescription,
    DialogHeader,
    DialogTitle,
} from '@/components/ui/dialog';
import { useMe } from '@/shell/me';
import { strings } from '@/strings';
import { ConditionForm } from './ConditionForm';
import { clauseDrafts, newClause, type ConditionDraft } from './draft';
import { useCondition, type ConditionDetail } from './queries';

const text = strings.conditions;

function draftOf(detail: ConditionDetail): ConditionDraft {
    return {
        id: detail.id,
        name: detail.name,
        description: detail.description ?? '',
        contextSchema: detail.contextSchema,
        match: detail.match,
        clauses: clauseDrafts(detail.clauses),
        comment: '',
    };
}

function emptyDraft(contextSchema: string): ConditionDraft {
    return {
        id: '',
        name: '',
        description: '',
        contextSchema,
        match: 'all',
        clauses: [newClause()],
        comment: '',
    };
}

/**
 * The condition editor (SPEC 2 section 6.5). It is open while it is there. A save creates a version and calls
 * `onSaved`, then `onClose`. Viewers, and everyone for an archived condition, can only read and try it.
 */
export function ConditionEditorDialog({
    mode,
    conditionId,
    contextSchema,
    onSaved,
    onClose,
}: {
    mode: 'create' | 'edit';
    /** The condition to edit. */
    conditionId?: string;
    /** For `create`: the schema the new condition must have. */
    contextSchema?: string;
    onSaved?: (id: string, version: number) => void;
    onClose: () => void;
}) {
    const me = useMe();
    const detail = useCondition(mode === 'edit' ? conditionId : undefined);
    const [pending, setPending] = useState(false);
    const [edited, setEdited] = useState(false);
    /** Whether Escape was pressed on something typed, which it does not discard. */
    const [kept, setKept] = useState(false);
    // The dialog has no trigger of its own, so it remembers where the focus goes back to.
    const [opener] = useState(() => document.activeElement);
    // Taken once: a later answer must not replace what is being typed.
    const [created] = useState(() => emptyDraft(contextSchema ?? ''));

    const readOnly = !me.canEdit || detail.data?.archived === true;
    const title = mode === 'create' ? text.newTitle : readOnly ? text.viewTitle : text.editTitle;
    const loaded = mode === 'edit' && detail.isFetchedAfterMount ? detail.data : undefined;

    return (
        <Dialog
            open
            onOpenChange={(open) => {
                if (!open && !pending) {
                    onClose();
                }
            }}
        >
            <DialogContent
                className="max-h-[calc(100dvh-2rem)] grid-cols-[minmax(0,1fr)] overflow-y-auto sm:max-w-3xl"
                // A click beside the dialog must not throw away what was typed.
                onInteractOutside={(event) => {
                    event.preventDefault();
                }}
                // Nor may Escape.
                onEscapeKeyDown={(event) => {
                    if (edited) {
                        event.preventDefault();
                        setKept(true);
                    }
                }}
                onCloseAutoFocus={(event) => {
                    if (opener instanceof HTMLElement && opener.isConnected) {
                        event.preventDefault();
                        opener.focus();
                    }
                }}
            >
                <DialogHeader>
                    <DialogTitle>{title}</DialogTitle>
                    <DialogDescription>
                        {mode === 'create' ? text.newDescription : text.editDescription}
                    </DialogDescription>
                </DialogHeader>
                {detail.error && !loaded && (
                    <ProblemAlert
                        title={text.oneLoadFailed}
                        error={detail.error}
                        onRetry={() => void detail.refetch()}
                    />
                )}
                {mode === 'edit' && !loaded && !detail.error && <Loading />}
                {(mode === 'create' || loaded) && (
                    <ConditionForm
                        mode={mode}
                        initial={loaded ? draftOf(loaded) : created}
                        schemaFixed={mode === 'edit' || contextSchema !== undefined}
                        readOnly={readOnly}
                        onPending={setPending}
                        onEdited={setEdited}
                        onSaved={(id, version) => {
                            onSaved?.(id, version);
                            onClose();
                        }}
                        onCancel={onClose}
                    />
                )}
                <p role="status" className="text-sm text-muted-foreground empty:hidden">
                    {kept && edited ? strings.common.keptOpen : ''}
                </p>
            </DialogContent>
        </Dialog>
    );
}
