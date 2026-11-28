import { parameterNames } from '@/catalog/parameters';
import { strings } from '@/strings';
import type { CodeRule, ConditionInfo, GraphNode } from './types';

/** A parameter or clause value as text; the items of a list are separated by commas. */
export function formatValue(value: unknown): string {
    if (Array.isArray(value)) {
        return value.map(formatValue).join(', ');
    }
    return typeof value === 'string' ? value : JSON.stringify(value);
}

/**
 * The parameters of a code rule node in the order of the rule's schema, then by name. The database does not keep the
 * order of the members, so it cannot be used.
 */
export function parametersOf(node: GraphNode, rule?: CodeRule): [string, unknown][] {
    const { parameters } = node;
    if (typeof parameters !== 'object' || parameters === null || Array.isArray(parameters)) {
        return [];
    }
    const declared = parameterNames(rule?.parameterSchema);
    const rank = (name: string) => {
        const index = declared.indexOf(name);
        return index < 0 ? declared.length : index;
    };
    return Object.entries(parameters).sort(([a], [b]) => rank(a) - rank(b) || a.localeCompare(b));
}

export function parameterSummary(node: GraphNode, rule?: CodeRule): string {
    return parametersOf(node, rule)
        .map(([name, value]) => `${name}: ${formatValue(value)}`)
        .join('; ');
}

export function clauseSummary(condition: ConditionInfo): string {
    const clauses = Array.isArray(condition.clauses) ? (condition.clauses as unknown[]) : [];
    return clauses
        .map(clauseText)
        .join(` ${condition.match === 'any' ? strings.canvas.or : strings.canvas.and} `);
}

function clauseText(clause: unknown): string {
    const { field, operator, value } = (clause ?? {}) as Record<string, unknown>;
    const name = String(operator);
    const words = (strings.canvas.operators as Record<string, string>)[name] ?? name;
    const text = `${String(field)} ${words}`;
    if (value === undefined || value === null) {
        return text;
    }
    if (name === 'between' && Array.isArray(value)) {
        return `${text} ${value.map(formatValue).join(` ${strings.canvas.and} `)}`;
    }
    return Array.isArray(value)
        ? `${text} (${formatValue(value)})`
        : `${text} ${formatValue(value)}`;
}
