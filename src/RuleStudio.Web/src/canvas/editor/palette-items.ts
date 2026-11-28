import type { CodeRule, ConditionInfo, GraphNode } from '@/canvas/types';

export type PaletteGroup = 'gates' | 'conditions' | 'codeRules';

/** Something the palette offers: what it shows, and the node it adds. */
export interface PaletteItem {
    /** Unique in the palette; this is what a drag carries. */
    key: string;
    group: PaletteGroup;
    label: string;
    /** The id of the condition or C# rule. The search looks here too. */
    detail?: string;
    version?: number;
    deprecated?: boolean;
    node: Omit<GraphNode, 'id' | 'position'>;
}

/** What a drag from the palette carries: the key of the item. */
export const dragType = 'application/x-rule-studio-node';

/** The four gates, then the conditions and the C# rules a rule set with this context schema can use. */
export function paletteItems(
    conditions: readonly ConditionInfo[],
    codeRules: readonly CodeRule[],
    contextSchema: string,
): PaletteItem[] {
    return [
        ...['and', 'or', 'xor', 'not'].map((operator): PaletteItem => ({
            key: `gate:${operator}`,
            group: 'gates',
            label: operator.toUpperCase(),
            node: { type: 'gate', operator },
        })),
        ...conditions.map((condition): PaletteItem => ({
            key: `condition:${condition.id}`,
            group: 'conditions',
            label: condition.name,
            detail: condition.id,
            version: condition.version,
            node: {
                type: 'condition',
                condition: { id: condition.id, version: condition.version },
            },
        })),
        ...codeRules
            .filter((rule) => rule.contextSchema === contextSchema)
            .map((rule): PaletteItem => ({
                key: `codeRule:${rule.id}`,
                group: 'codeRules',
                label: rule.displayName,
                detail: rule.id,
                deprecated: rule.deprecated,
                node: { type: 'codeRule', rule: rule.id },
            })),
    ];
}

export function searchItems(items: readonly PaletteItem[], search: string): PaletteItem[] {
    const wanted = search.trim().toLowerCase();
    return items.filter((item) =>
        [item.label, item.detail ?? ''].some((value) => value.toLowerCase().includes(wanted)),
    );
}
