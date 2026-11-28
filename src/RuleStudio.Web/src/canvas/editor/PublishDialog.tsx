import { useMutation } from '@tanstack/react-query';
import { CircleCheckIcon } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import { isComment } from '@/components/comment';
import { CommentField } from '@/components/CommentField';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import {
    Dialog,
    DialogContent,
    DialogDescription,
    DialogFooter,
    DialogHeader,
    DialogTitle,
} from '@/components/ui/dialog';
import { strings } from '@/strings';
import { PublishRefusal } from './PublishRefusal';
import { isStale, type DraftSaving } from './useDraftSaving';

const text = strings.publish;

/** Publishes the draft that the canvas shows, saving it first when needed. Mounted while it is open. */
export function PublishDialog({
    ruleSetId,
    saving,
    fourEyes,
    onClose,
}: {
    ruleSetId: string;
    saving: DraftSaving;
    fourEyes: boolean;
    onClose: () => void;
}) {
    const [comment, setComment] = useState('');
    // As it was when the dialog opened: the save of the publish itself must not change what the dialog says.
    const [saveFirst] = useState(saving.needsSave);
    const { reload } = saving;

    const publish = useMutation({
        mutationFn: async () => {
            let draftEtag: string;
            try {
                draftEtag = await saving.storeForPublish();
            } catch (cause) {
                throw new Error(text.saveFailed, { cause });
            }
            return expectData(
                await api.POST('/api/v1/rule-sets/{id}/publish', {
                    params: { path: { id: ruleSetId } },
                    body: { draftEtag, comment: comment.trim() },
                }),
            );
        },
        // The test results of a refusal can name context fields.
        gcTime: 0,
        onSuccess: () => {
            // The draft is gone: the editor goes on with what a new one starts from. This also reads the header and the
            // versions of the rule set again.
            reload.mutate();
        },
        onError: (error) => {
            // The conflict of a save has a dialog of its own.
            if (isStale(error.cause)) {
                onClose();
            }
        },
    });
    // The save would make this Publisher the last editor, whom four eyes refuses. It would also take away the right to
    // publish what someone else saved last.
    const blocked = fourEyes && saveFirst;
    const published = publish.data?.version;
    const busy = publish.isPending || reload.isPending;
    const saveFailed = publish.error?.message === text.saveFailed;

    return (
        <Dialog
            open
            onOpenChange={(open) => {
                if (!open && !busy) {
                    onClose();
                }
            }}
        >
            <DialogContent
                showCloseButton={false}
                className="max-h-[calc(100vh-2rem)] overflow-y-auto"
            >
                <DialogHeader>
                    <DialogTitle>{text.title}</DialogTitle>
                    <DialogDescription>{text.description}</DialogDescription>
                </DialogHeader>
                {published !== undefined ? (
                    <>
                        <p role="status" className="flex items-center gap-2 text-sm font-medium">
                            <CircleCheckIcon aria-hidden="true" className="size-4 text-green-700" />
                            {text.done(published)}
                        </p>
                        {reload.error && (
                            <ProblemAlert
                                title={strings.saving.reloadFailed}
                                error={reload.error}
                                onRetry={() => {
                                    reload.mutate();
                                }}
                            />
                        )}
                        <DialogFooter>
                            <Button asChild variant="outline">
                                <Link to={`/rule-sets/${ruleSetId}/history`}>{text.history}</Link>
                            </Button>
                            <Button disabled={reload.isPending} onClick={onClose}>
                                {strings.common.close}
                            </Button>
                        </DialogFooter>
                    </>
                ) : (
                    <form
                        noValidate
                        className="space-y-4"
                        onSubmit={(event) => {
                            event.preventDefault();
                            if (isComment(comment) && !busy && !blocked) {
                                publish.mutate();
                            }
                        }}
                    >
                        {saveFirst && (
                            <div className="space-y-1 text-sm">
                                <p>{text.saveFirst}</p>
                                {blocked && <p className="text-amber-800">{text.fourEyes}</p>}
                            </div>
                        )}
                        <CommentField
                            label={text.comment}
                            hint={text.commentHint}
                            value={comment}
                            onChange={setComment}
                        />
                        {publish.error &&
                            (saveFailed ? (
                                <ProblemAlert title={text.saveFailed} error={publish.error.cause} />
                            ) : (
                                <PublishRefusal error={publish.error} />
                            ))}
                        {reload.error && (
                            <ProblemAlert
                                title={strings.saving.reloadFailed}
                                error={reload.error}
                            />
                        )}
                        <DialogFooter>
                            <Button
                                type="button"
                                variant="outline"
                                disabled={busy}
                                onClick={onClose}
                            >
                                {strings.common.cancel}
                            </Button>
                            {isStale(publish.error) ? (
                                <Button
                                    type="button"
                                    disabled={busy}
                                    onClick={() => {
                                        reload.mutate(undefined, { onSuccess: onClose });
                                    }}
                                >
                                    {text.reload}
                                </Button>
                            ) : (
                                <Button
                                    type="submit"
                                    disabled={!isComment(comment) || busy || blocked}
                                >
                                    {publish.isPending
                                        ? text.publishing
                                        : saveFirst
                                          ? text.saveAndConfirm
                                          : text.confirm}
                                </Button>
                            )}
                        </DialogFooter>
                    </form>
                )}
            </DialogContent>
        </Dialog>
    );
}
