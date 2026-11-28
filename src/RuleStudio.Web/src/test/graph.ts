import type { Catalog, CodeRule, Graph, GraphNode } from '@/canvas/types';

const at = { x: 0, y: 0 };

export function gate(id: string, operator: string): GraphNode {
    return { id, type: 'gate', operator, position: at };
}

export function rule(id: string, name: string, parameters?: unknown): GraphNode {
    return { id, type: 'codeRule', rule: name, parameters, position: at };
}

export function condition(id: string, name: string, version = 1): GraphNode {
    return { id, type: 'condition', condition: { id: name, version }, position: at };
}

/** A graph with the decision and the given nodes; each edge is [source, target, order?]. */
export function graph(nodes: GraphNode[], edges: [string, string, number?][] = []): Graph {
    return {
        schemaVersion: 1,
        contextSchema: 'loan-application',
        evaluationMode: 'ShortCircuit',
        nodes: [{ id: 'decision', type: 'decision', position: at }, ...nodes],
        edges: edges.map(([source, target, order], index) => ({
            id: `e${index + 1}`,
            source,
            target,
            order,
        })),
    };
}

/** The example of SPEC 2 section 10. */
export const example = graph(
    [
        gate('n-and', 'and'),
        condition('n-adult', 'applicant.is-adult', 2),
        gate('n-or', 'or'),
        rule('n-country', 'applicant.country-in', { countries: ['BE', 'LU', 'NL'] }),
        rule('n-guarantor', 'loan.has-guarantor'),
        gate('n-not', 'not'),
        rule('n-blacklisted', 'applicant.is-blacklisted'),
    ],
    [
        ['n-and', 'decision'],
        ['n-adult', 'n-and', 10],
        ['n-or', 'n-and', 20],
        ['n-not', 'n-and', 30],
        ['n-country', 'n-or', 10],
        ['n-guarantor', 'n-or', 20],
        ['n-blacklisted', 'n-not', 10],
    ],
);

function codeRule(id: string, displayName: string, over: Partial<CodeRule> = {}): CodeRule {
    return {
        id,
        displayName,
        description: `${displayName}.`,
        contextSchema: 'loan-application',
        parameterSchema: { type: 'object' },
        deprecated: false,
        usedBy: 0,
        ...over,
    };
}

export const codeRules: [CodeRule, ...CodeRule[]] = [
    codeRule('applicant.country-in', 'Country in list', {
        usedBy: 2,
        parameterSchema: {
            type: 'object',
            properties: { countries: { type: 'array', items: { type: 'string' } } },
            required: ['countries'],
        },
    }),
    codeRule('loan.has-guarantor', 'Has guarantor', { deprecated: true, usedBy: 1 }),
    codeRule('applicant.is-blacklisted', 'Is blacklisted'),
];

export const adult: Catalog['conditions'][number] = {
    id: 'applicant.is-adult',
    version: 2,
    name: 'Applicant is an adult',
    match: 'all',
    clauses: [{ field: 'applicant.age', operator: 'gte', value: 18 }],
};

export const catalog: Catalog = { codeRules, conditions: [adult] };
