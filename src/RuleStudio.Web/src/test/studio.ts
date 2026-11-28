import type { components } from '@/api/schema';
import { json, me, serve } from './server';

export type RuleSet = components['schemas']['RuleSetListItem'];

export const editor = {
    ...me,
    name: 'eve',
    roles: ['RuleStudio.Viewer', 'RuleStudio.Editor'],
    canEdit: true,
};

export function ruleSet(id: string, over: Partial<RuleSet> = {}): RuleSet {
    return {
        id,
        name: id,
        description: null,
        contextSchema: 'person',
        activeVersion: null,
        hasDraft: false,
        draftUpdatedBy: null,
        draftUpdatedAt: null,
        lastPublishedBy: null,
        lastPublishedAt: null,
        archived: false,
        ...over,
    };
}

export const schemas = [
    { id: 'person', name: 'Person', jsonSchema: {} },
    { id: 'order', name: 'Order', jsonSchema: {} },
];

interface Host {
    user?: typeof me;
    ruleSets?: RuleSet[];
    /** Answers instead of the defaults when it returns something. */
    handle?: (request: Request, path: string) => Response | undefined;
}

/** A host with a user, rule sets and context schemas. */
export function serveStudio({ user = me, ruleSets = [], handle }: Host = {}): Request[] {
    return serve((request) => {
        const path = new URL(request.url).pathname;
        const own = handle?.(request, path);
        if (own) {
            return own;
        }
        if (request.method === 'GET') {
            switch (path) {
                case '/api/v1/me':
                    return json(200, user);
                case '/api/v1/rule-sets':
                    return json(200, ruleSets);
                case '/api/v1/catalog/context-schemas':
                    return json(200, schemas);
            }
        }
        return json(404, { type: 'not-found', title: 'Not Found' });
    });
}
