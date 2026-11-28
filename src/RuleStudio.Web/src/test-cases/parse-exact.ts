// JSON source text access (Edge and Chrome 114 and later), which the TypeScript library does not know yet.
const exact = JSON as typeof JSON & { rawJSON: (text: string) => unknown };

/**
 * Parses JSON so that `JSON.stringify` writes every number as it was read: a context with a large or very precise number
 * must not change when it is shown and saved again. The numbers are not usable as numbers.
 */
export function parseExact(text: string): unknown {
    return JSON.parse(text, function (_key, value: unknown, ...rest: unknown[]) {
        const source = (rest[0] as { source?: string } | undefined)?.source;
        return typeof value === 'number' && source !== undefined ? exact.rawJSON(source) : value;
    });
}
