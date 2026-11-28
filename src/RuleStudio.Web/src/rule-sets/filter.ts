import type { RuleSetListItem } from './queries';

/**
 * The rule sets whose name or id contains the search text (any case) and that have the context schema, if one is
 * chosen. The same rules as the API's `search` and `contextSchema`; the whole list is here already.
 */
export function filterRuleSets(
    ruleSets: RuleSetListItem[],
    search: string,
    contextSchema: string,
): RuleSetListItem[] {
    const text = search.trim().toLowerCase();
    return ruleSets.filter(
        (ruleSet) =>
            (contextSchema === '' || ruleSet.contextSchema === contextSchema) &&
            (ruleSet.name.toLowerCase().includes(text) || ruleSet.id.toLowerCase().includes(text)),
    );
}
