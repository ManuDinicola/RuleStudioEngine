import { formatValue } from '@/canvas/values';
import { strings } from '@/strings';

/** A clause as a sentence, such as `applicant.age >= 18`. A part that is not there yet is left out. */
export function clauseSentence(clause: unknown): string {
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
