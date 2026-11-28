import type { Graph } from '@/canvas/types';
import { adult, codeRules, graph } from './graph';
import { json } from './server';
import { editor, ruleSet, serveStudio } from './studio';

const otherSchema = {
    ...codeRules[0],
    id: 'order.is-big',
    displayName: 'Order is big',
    contextSchema: 'order',
};

type Handle = (request: Request, path: string) => Response | undefined;

/** The host's answer with a draft and its entity tag. */
export function draftAnswer(draft: Graph, etag: string): Response {
    const response = json(200, {
        graph: draft,
        basedOnVersion: null,
        updatedAt: null,
        updatedBy: null,
        // The tag of a draft that is not stored names the versions it starts from.
        exists: !etag.startsWith('"new'),
    });
    response.headers.set('ETag', etag);
    return response;
}

/**
 * The API of the editor of the rule set `loan`, whose draft is `draft` under the entity tag `"1"`. `own` answers
 * instead when it returns something.
 */
export function serveEditor(
    user = editor,
    archived = false,
    draft: Graph = graph([]),
    own?: Handle,
) {
    return serveStudio({
        user,
        handle: (request, path) => {
            const answer = own?.(request, path);
            if (answer) {
                return answer;
            }
            switch (path) {
                case '/api/v1/rule-sets/loan/draft/validate':
                    return json(200, { problems: [] });
                case '/api/v1/catalog/code-rules':
                    return json(200, [...codeRules, otherSchema]);
                case '/api/v1/conditions':
                    return json(200, [{ ...adult, latestVersion: adult.version }]);
                case '/api/v1/conditions/applicant.is-adult':
                    return json(200, { id: adult.id, name: adult.name, versions: [adult] });
                case '/api/v1/rule-sets/loan':
                    return json(200, {
                        ...ruleSet('loan', { name: 'Loan', archived }),
                        versions: [],
                    });
                case '/api/v1/rule-sets/loan/draft':
                    return draftAnswer(draft, '"1"');
                default:
                    return undefined;
            }
        },
    });
}
