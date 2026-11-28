import { useMutation } from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import { logicKey, toOverlay } from '@/canvas/overlay';
import type { Graph } from '@/canvas/types';
import { exampleContext } from '@/conditions/example-context';
import { useContextSchemas } from '@/rule-sets/queries';
import { bodyWithContext, contextError } from './parse-context';

interface Asked {
    graph: Graph;
    key: string;
    context: string;
}

/**
 * The test run of the editor: the context and the last answer. Both live here, in memory only, so that they stay while
 * another tab is shown. The context may hold personal data: it is never logged or stored in the browser.
 */
export function useTestRun(ruleSetId: string, graph: Graph) {
    const schemas = useContextSchemas();
    const schema = schemas.data?.find((known) => known.id === graph.contextSchema)?.jsonSchema;
    const example = useMemo(
        () => (schema === undefined ? '' : JSON.stringify(exampleContext(schema), null, 2)),
        [schema],
    );
    const [typed, setTyped] = useState<string | null>(null);
    const context = typed ?? example;
    const [attempted, setAttempted] = useState(false);

    const mutation = useMutation({
        mutationFn: async (asked: Asked) =>
            expectData(
                await api.POST('/api/v1/rule-sets/{id}/draft/test-run', {
                    params: { path: { id: ruleSetId } },
                    body: { graph: asked.graph, context: null },
                    bodySerializer: () => bodyWithContext({ graph: asked.graph }, asked.context),
                }),
            ),
        gcTime: 0,
    });
    // An answer is only about the graph it was asked for.
    const key = useMemo(() => logicKey(graph), [graph]);
    const asked = mutation.variables;
    const current = asked?.key === key;
    const outcome = current ? mutation.data : undefined;
    const overlay = useMemo(() => outcome && toOverlay(outcome), [outcome]);

    /** Answers whether the context can be sent, and from now on shows why not. */
    function check() {
        setAttempted(true);
        return contextError(context) === undefined;
    }

    return {
        schema,
        schemaError: schemas.error,
        context,
        setContext: setTyped,
        /** Why the context cannot be sent, once a run or a save was tried. */
        invalid: attempted ? contextError(context) : undefined,
        check,
        run: () => {
            if (check()) {
                mutation.mutate({ graph, key, context });
            }
        },
        running: mutation.isPending,
        outcome,
        overlay,
        error: current ? mutation.error : null,
        /** The decision of this very context and graph, when they were run. */
        decision: asked?.context === context ? outcome?.decision : undefined,
    };
}

export type TestRun = ReturnType<typeof useTestRun>;
