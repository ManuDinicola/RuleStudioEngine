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

/** The API of the editor of the rule set `loan`, whose draft is `draft`. */
export function serveEditor(user = editor, archived = false, draft: Graph = graph([])) {
    return serveStudio({
        user,
        handle: (_, path) => {
            switch (path) {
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
                    return json(200, {
                        graph: draft,
                        basedOnVersion: null,
                        updatedAt: null,
                        updatedBy: null,
                        exists: true,
                    });
                default:
                    return undefined;
            }
        },
    });
}
