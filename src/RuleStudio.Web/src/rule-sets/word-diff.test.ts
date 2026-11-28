import { describe, expect, it } from 'vitest';
import { wordDiff } from './word-diff';

describe('the word diff of two formulas', () => {
    it('marks nothing when they are the same', () => {
        expect(wordDiff('a AND b', 'a AND b')).toEqual([{ kind: 'same', text: 'a AND b' }]);
    });

    it('marks a changed word and keeps the rest', () => {
        expect(wordDiff('a AND b AND c', 'a OR b AND c')).toEqual([
            { kind: 'same', text: 'a ' },
            { kind: 'removed', text: 'AND' },
            { kind: 'added', text: 'OR' },
            { kind: 'same', text: ' b AND c' },
        ]);
    });

    it('takes brackets and commas as words of their own', () => {
        const parts = wordDiff('x AND in(BE, LU)', 'x AND in(BE, NL)');
        expect(parts.filter((part) => part.kind !== 'same')).toEqual([
            { kind: 'removed', text: 'LU' },
            { kind: 'added', text: 'NL' },
        ]);
    });

    it('rebuilds both texts, also for added and removed ends', () => {
        const before = '(a OR b) AND NOT c';
        const after = 'NOT c AND (a XOR d) AND e';
        const parts = wordDiff(before, after);
        const without = (left: 'added' | 'removed') =>
            parts
                .filter((part) => part.kind !== left)
                .map((part) => part.text)
                .join('');
        expect(without('added')).toBe(before);
        expect(without('removed')).toBe(after);
    });
});
