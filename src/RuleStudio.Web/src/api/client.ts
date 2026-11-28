import createClient, { type Middleware } from 'openapi-fetch';
import { ApiError } from './api-error';
import type { components, paths } from './schema';

const antiforgeryHeader = 'X-XSRF-TOKEN';
const reads = new Set(['GET', 'HEAD', 'OPTIONS']);

/**
 * A client of the Studio API, typed by the generated schema. Every call that does not succeed throws an
 * {@link ApiError}, so `data` is the answer. Changing calls get the antiforgery token of `GET /api/v1/me`, which is
 * fetched when needed.
 */
export function createApiClient() {
    const client = createClient<paths>({
        // Same origin: the host serves the SPA, and the dev server proxies to it.
        baseUrl: window.location.origin,
        credentials: 'same-origin',
        // Looked up on every call, so that tests can replace it.
        fetch: (request) => globalThis.fetch(request),
    });

    let token: Promise<string> | undefined;

    async function fetchToken(): Promise<string> {
        const { data } = await client.GET('/api/v1/me');
        if (!data) {
            throw new Error('GET /api/v1/me answered without a body.');
        }
        return data.antiforgeryToken;
    }

    const middleware: Middleware = {
        async onRequest({ request }) {
            if (reads.has(request.method)) {
                return;
            }
            token ??= fetchToken().catch((error: unknown) => {
                token = undefined;
                throw error;
            });
            request.headers.set(antiforgeryHeader, await token);
        },
        async onResponse({ request, response, schemaPath }) {
            if (!response.ok) {
                // The token belongs to the user and to the host's keys: after a new sign-in or a restart of the host it is
                // refused (400). The next change fetches a new one.
                if (
                    !reads.has(request.method) &&
                    (response.status === 400 || response.status === 401)
                ) {
                    token = undefined;
                }
                throw await ApiError.fromResponse(response);
            }
            if (schemaPath === '/api/v1/me') {
                const me = (await response.clone().json()) as components['schemas']['MeResponse'];
                token = Promise.resolve(me.antiforgeryToken);
            }
        },
        onError({ error }) {
            // An aborted call stays what it is: whoever aborted it expects that.
            return isAbort(error) ? undefined : ApiError.network(error);
        },
    };
    client.use(middleware);
    return client;
}

// A DOMException is not an Error everywhere, so the name alone tells.
function isAbort(error: unknown): boolean {
    return (
        typeof error === 'object' &&
        error !== null &&
        'name' in error &&
        error.name === 'AbortError'
    );
}

export const api = createApiClient();
