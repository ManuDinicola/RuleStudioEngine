import { vi } from 'vitest';

/** A JSON answer; errors are problem details, as the host sends them. */
export function json(status: number, body: unknown): Response {
    return new Response(JSON.stringify(body), {
        status,
        headers: { 'Content-Type': status < 400 ? 'application/json' : 'application/problem+json' },
    });
}

export const me = {
    name: 'ann',
    roles: ['RuleStudio.Viewer'],
    canEdit: false,
    canPublish: false,
    fourEyes: true,
    antiforgeryToken: 'token-1',
};

/** Replaces fetch with the handler and records the requests it got. */
export function serve(handler: (request: Request) => Response): Request[] {
    const requests: Request[] = [];
    vi.stubGlobal('fetch', (request: Request) => {
        requests.push(request);
        return Promise.resolve(handler(request));
    });
    return requests;
}
