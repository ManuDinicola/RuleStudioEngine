import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useRef, useState } from 'react';
import { ApiError } from '@/api/api-error';
import { api } from '@/api/client';
import { positioned } from '@/canvas/layout';
import type { Graph } from '@/canvas/types';
import { draftQuery, readDraft, ruleSetsKey, type Draft } from '@/rule-sets/queries';
import type { EditorStore } from './store';

export const isStale = (error: unknown) =>
    error instanceof ApiError && error.type === 'draft-conflict';

/**
 * Whether the entity tag is one of a draft the host does not store yet. Such a tag also names the versions the draft
 * starts from ("new-3-2"), so that a save after a publish or a retirement is a conflict.
 */
const isUnstored = (etag: string) => etag.startsWith('"new');

/**
 * Saving, discarding and reloading the draft of one editor. The entity tag is the one of the graph the editor holds:
 * it changes only with a save or a reload from here, never because the draft was read again in the background.
 * Else a save would overwrite what someone else saved without a word.
 */
export function useDraftSaving(
    ruleSetId: string,
    store: EditorStore,
    initialEtag: string,
    /** Called after the canvas got another graph from the host. */
    onReloaded: () => void,
) {
    const queryClient = useQueryClient();
    const etag = useRef(initialEtag);
    const busy = useRef(false);
    const [conflict, setConflict] = useState(false);
    /** Whether the save that was refused was of a draft that was not stored. */
    const [conflictOnNew, setConflictOnNew] = useState(false);
    const { queryKey } = draftQuery(ruleSetId);

    /** Shows the draft's new state around the editor: its header and the list of rule sets. */
    async function remember(draft: Draft) {
        await queryClient.cancelQueries({ queryKey });
        queryClient.setQueryData(queryKey, draft);
        void queryClient.invalidateQueries({ queryKey: ruleSetsKey, exact: true });
        void queryClient.invalidateQueries({ queryKey: [...ruleSetsKey, ruleSetId], exact: true });
    }

    async function load() {
        // A read that is under way may have started before the change that is asked for.
        await queryClient.cancelQueries({ queryKey });
        const draft = await queryClient.query({ ...draftQuery(ruleSetId), staleTime: 0 });
        etag.current = draft.etag;
        store.getState().reset(positioned(draft.graph));
        await remember(draft);
        onReloaded();
    }

    /** Opens the dialog of a refused save or discard. */
    function showConflict() {
        setConflictOnNew(isUnstored(etag.current));
        setConflict(true);
    }

    const save = useMutation({
        mutationFn: async (graph: Graph) =>
            readDraft(
                await api.PUT('/api/v1/rule-sets/{id}/draft', {
                    params: { path: { id: ruleSetId }, header: { 'If-Match': etag.current } },
                    body: graph,
                }),
            ),
        onSuccess: async (draft, sent) => {
            etag.current = draft.etag;
            store.getState().markSaved(sent);
            await remember(draft);
        },
        onError: (error) => {
            if (isStale(error)) {
                showConflict();
            }
        },
        onSettled: () => {
            busy.current = false;
        },
    });

    const reload = useMutation({
        mutationFn: load,
        onSuccess: () => {
            setConflict(false);
            save.reset();
        },
    });

    const discard = useMutation({
        mutationFn: async () => {
            try {
                await api.DELETE('/api/v1/rule-sets/{id}/draft', {
                    params: { path: { id: ruleSetId }, header: { 'If-Match': etag.current } },
                });
            } catch (error) {
                // Someone else discarded it already.
                if (!(error instanceof ApiError && error.status === 404)) {
                    throw error;
                }
            }
            await load();
        },
        onSuccess: () => {
            save.reset();
        },
        onError: (error) => {
            if (isStale(error)) {
                showConflict();
            }
        },
    });

    /** Whether publishing has to save first: there are changes, or the host has no stored draft. */
    const needsSave = () => store.getState().dirty || isUnstored(etag.current);

    /** Saves if needed, and gives the entity tag of the stored draft, which is then what the canvas shows. */
    async function storeForPublish(): Promise<string> {
        if (needsSave()) {
            busy.current = true;
            await save.mutateAsync(store.getState().graph);
        }
        return etag.current;
    }

    return {
        needsSave,
        storeForPublish,
        /** Saves the changes, if there are any and no save is under way. */
        saveNow: () => {
            const { dirty, graph } = store.getState();
            if (dirty && !busy.current && !conflict && !reload.isPending && !discard.isPending) {
                busy.current = true;
                save.mutate(graph);
            }
        },
        saving: save.isPending,
        saved: save.isSuccess,
        /** Why the last save failed, unless the conflict dialog says so. */
        saveError: isStale(save.error) ? null : save.error,
        conflict,
        conflictOnNew,
        closeConflict: () => {
            setConflict(false);
            reload.reset();
        },
        reload,
        discard,
    };
}

export type DraftSaving = ReturnType<typeof useDraftSaving>;
