// Canvas graphs (SPEC 2 section 10) and contexts. All data is fictitious.

export interface GraphNode {
    id: string;
    type: 'decision' | 'gate' | 'condition' | 'codeRule';
    position: { x: number; y: number };
    operator?: string;
    condition?: { id: string; version: number };
    rule?: string;
    parameters?: Record<string, unknown>;
}

export interface GraphEdge {
    id: string;
    source: string;
    target: string;
    order?: number;
}

export interface Graph {
    schemaVersion: 1;
    contextSchema: string;
    evaluationMode: 'ShortCircuit' | 'Full';
    nodes: GraphNode[];
    edges: GraphEdge[];
}

export function graph(nodes: GraphNode[], edges: [string, string, number?][]): Graph {
    return {
        schemaVersion: 1,
        contextSchema: 'loan-application',
        evaluationMode: 'ShortCircuit',
        nodes,
        edges: edges.map(([source, target, order], index) => ({
            id: `e${String(index + 1)}`,
            source,
            target,
            ...(order === undefined ? {} : { order }),
        })),
    };
}

export const decision = (x = 800, y = 160): GraphNode => ({
    id: 'decision',
    type: 'decision',
    position: { x, y },
});

export const gate = (id: string, operator: string, x: number, y: number): GraphNode => ({
    id,
    type: 'gate',
    operator,
    position: { x, y },
});

export const codeRule = (
    id: string,
    rule: string,
    x: number,
    y: number,
    parameters?: Record<string, unknown>,
): GraphNode => ({
    id,
    type: 'codeRule',
    rule,
    position: { x, y },
    ...(parameters ? { parameters } : {}),
});

export const condition = (
    id: string,
    conditionId: string,
    version: number,
    x: number,
    y: number,
): GraphNode => ({
    id,
    type: 'condition',
    condition: { id: conditionId, version },
    position: { x, y },
});

/** One code rule into the decision: at least `age` years old. */
export const ageGraph = (age: number): Graph =>
    graph(
        [
            decision(500, 100),
            codeRule('n-age', 'applicant.minimum-age', 100, 100, { minimumAge: age }),
        ],
        [['n-age', 'decision']],
    );

/** The graph of SPEC 2 section 10, with the given condition as `n-adult`. */
export const loanGraph = (adult: string, version = 1): Graph =>
    graph(
        [
            decision(980, 200),
            gate('n-and', 'and', 780, 200),
            condition('n-adult', adult, version, 60, 40),
            gate('n-or', 'or', 540, 200),
            codeRule('n-country', 'applicant.country-in', 60, 160, {
                countries: ['BE', 'LU', 'NL'],
            }),
            codeRule('n-guarantor', 'loan.has-guarantor', 60, 260),
            gate('n-not', 'not', 540, 360),
            codeRule('n-blacklisted', 'applicant.is-blacklisted', 60, 360),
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

/** The context of SPEC 1 section 6.1. */
export const specContext = {
    applicant: { age: 34, countryCode: 'FR', isBlacklisted: false },
    amount: 25000,
    hasGuarantor: true,
};

export const aged = (age: number) => ({
    applicant: { age, countryCode: 'BE', isBlacklisted: false },
    amount: 1000,
    hasGuarantor: false,
});

export const isAdult = [{ field: 'applicant.age', operator: 'gte', value: 18 }];
