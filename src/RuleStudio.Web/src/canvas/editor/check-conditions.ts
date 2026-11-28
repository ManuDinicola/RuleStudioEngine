import { ApiError } from '@/api/api-error';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import { strings } from '@/strings';
import type { InlineCondition } from './graph-import';
import { sameValue } from './same';

async function find(id: string) {
    try {
        return expectData(await api.GET('/api/v1/conditions/{id}', { params: { path: { id } } }));
    } catch (error) {
        if (error instanceof ApiError && error.status === 404) {
            return undefined;
        }
        throw error;
    }
}

/**
 * A graph only refers to a condition version, so the editor takes an inline condition only when the library has that
 * version with the same content. Else the import would silently change what the rule set decides.
 */
export async function checkConditions(conditions: readonly InlineCondition[]) {
    const library = new Map<string, Awaited<ReturnType<typeof find>>>();
    for (const inline of conditions) {
        if (!library.has(inline.id)) {
            library.set(inline.id, await find(inline.id));
        }
        const known = library
            .get(inline.id)
            ?.versions.find((version) => version.version === inline.version);
        if (!known) {
            throw new Error(strings.json.errors.noCondition(inline.id, inline.version));
        }
        const { match, clauses } = inline;
        if (!sameValue({ match, clauses }, { match: known.match, clauses: known.clauses })) {
            throw new Error(strings.json.errors.otherCondition(inline.id, inline.version));
        }
    }
}
