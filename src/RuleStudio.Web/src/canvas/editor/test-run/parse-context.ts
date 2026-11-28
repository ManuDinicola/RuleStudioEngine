import { asObject } from '@/conditions/schema-fields';
import { strings } from '@/strings';

/** Why a text cannot be sent as a context; undefined when it is a JSON object. */
export function contextError(text: string): string | undefined {
    try {
        return asObject(JSON.parse(text)) ? undefined : strings.testRun.notObject;
    } catch {
        return strings.testRun.notJson;
    }
}

/**
 * A request body with the context as it was typed: parsing it would round large and very precise numbers. The text
 * must have passed {@link contextError}.
 */
export function bodyWithContext(members: object, context: string): string {
    return `${JSON.stringify(members).slice(0, -1)},"context":${context}}`;
}
