import type { RJSFSchema, UiSchema } from '@rjsf/utils';

/** The field id of a change that is its own step to undo, such as an added tag. */
export const ownStep = 'own-step';

const isObject = (value: unknown): value is Record<string, unknown> =>
    typeof value === 'object' && value !== null && !Array.isArray(value);

/** Whether a schema allows this type, perhaps next to `null`. */
function is(schema: Record<string, unknown>, type: string): boolean {
    return [schema.type].flat().includes(type);
}

/** Gives every list of free texts, also inside objects, the tag input. */
export function tagsUiSchema(schema: RJSFSchema): UiSchema {
    const ui: UiSchema = {};
    for (const [name, property] of Object.entries(schema.properties ?? {})) {
        if (!isObject(property)) {
            continue;
        }
        const { items } = property;
        if (is(property, 'array') && isObject(items) && is(items, 'string') && !items.enum) {
            ui[name] = { 'ui:field': 'tags' };
        } else if (is(property, 'object')) {
            ui[name] = tagsUiSchema(property);
        }
    }
    return ui;
}
