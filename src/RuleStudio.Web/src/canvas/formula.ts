import { inputsByTarget } from './inputs';
import type { Catalog, Graph, GraphNode } from './types';
import { formatValue, parametersOf } from './values';

const missing = '?';

/**
 * The tree of the decision as one line (SPEC 2 section 6.7), also used to compare versions. A condition is its id, a
 * code rule the last part of its id with its parameter values. A missing input is a question mark.
 */
export function toFormula(graph: Graph, catalog: Catalog): string {
    const nodes = new Map(graph.nodes.map((node) => [node.id, node]));
    const inputs = inputsByTarget(graph);
    // The expression is a tree: a node is written once, which also ends a cycle.
    const written = new Set<string>();

    function write(id: string | undefined, nested: boolean): string {
        const node = id === undefined ? undefined : nodes.get(id);
        if (!node || written.has(node.id)) {
            return missing;
        }
        written.add(node.id);
        const sources = (inputs.get(node.id) ?? []).map((edge) => edge.source);
        switch (node.type) {
            case 'condition':
                return node.condition?.id ?? missing;
            case 'codeRule':
                return codeRule(node);
            case 'gate':
                return gate(node.operator ?? missing, sources, nested);
            default:
                return missing;
        }
    }

    function gate(operator: string, sources: string[], nested: boolean): string {
        const name = operator.toUpperCase();
        const terms = sources.map((source) => write(source, true));
        if (operator === 'not') {
            // More than one input is invalid; all of them are shown all the same.
            return `${name} ${terms.length > 1 ? `(${terms.join(', ')})` : (terms[0] ?? missing)}`;
        }
        while (terms.length < 2) {
            terms.push(missing);
        }
        const line = terms.join(` ${name} `);
        return nested ? `(${line})` : line;
    }

    function codeRule(node: GraphNode): string {
        if (!node.rule) {
            return missing;
        }
        const rule = catalog.codeRules.find((known) => known.id === node.rule);
        const name = node.rule.slice(node.rule.lastIndexOf('.') + 1);
        const values = parametersOf(node, rule).map(([, value]) => formatValue(value));
        return values.length === 0 ? name : `${name}(${values.join(', ')})`;
    }

    const decision = graph.nodes.find((node) => node.type === 'decision');
    return write(decision && inputs.get(decision.id)?.[0]?.source, false);
}
