export interface DiffPart {
    kind: 'same' | 'removed' | 'added';
    text: string;
}

// A run of spaces, a bracket or comma, or a word.
const tokens = (text: string) => text.match(/\s+|[(),]|[^\s(),]+/g) ?? [];

/**
 * What changed from one line of text to another, by words: the longest common sequence of words stays, the rest is
 * removed or added. Without the added parts it is `before`; without the removed parts, `after`.
 */
export function wordDiff(before: string, after: string): DiffPart[] {
    const a = tokens(before);
    const b = tokens(after);
    const width = b.length + 1;
    // common[i * width + j] is the length of the longest common sequence of a from i and b from j. A formula has at
    // most a few thousand words (a graph has at most 1000 nodes).
    const common = new Uint16Array((a.length + 1) * width);
    const length = (i: number, j: number) => common[i * width + j] ?? 0;
    for (let i = a.length - 1; i >= 0; i--) {
        for (let j = b.length - 1; j >= 0; j--) {
            common[i * width + j] =
                a[i] === b[j]
                    ? length(i + 1, j + 1) + 1
                    : Math.max(length(i + 1, j), length(i, j + 1));
        }
    }

    const parts: DiffPart[] = [];
    function push(kind: DiffPart['kind'], text: string) {
        const last = parts.at(-1);
        if (last?.kind === kind) {
            last.text += text;
        } else {
            parts.push({ kind, text });
        }
    }
    let i = 0;
    let j = 0;
    while (i < a.length || j < b.length) {
        const left = a[i];
        const right = b[j];
        if (left !== undefined && left === right) {
            push('same', left);
            i++;
            j++;
        } else if (
            left !== undefined &&
            (right === undefined || length(i + 1, j) >= length(i, j + 1))
        ) {
            push('removed', left);
            i++;
        } else if (right !== undefined) {
            push('added', right);
            j++;
        }
    }
    return parts;
}
