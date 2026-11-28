import { describe, expect, it, vi } from 'vitest';
import { json, me, serve } from '@/test/server';
import { ApiError } from './api-error';
import { createApiClient } from './client';

const path = (request: Request) => new URL(request.url).pathname;
const isMe = (request: Request) => path(request) === '/api/v1/me';
const token = (request: Request) => request.headers.get('X-XSRF-TOKEN');
const newRuleSet = { id: 'loan', name: 'Loan', description: null, contextSchema: 'loan' };
const meOr = (other: () => Response) => (request: Request) =>
    isMe(request) ? json(200, me) : other();

describe('antiforgery', () => {
    it('sends no token, and asks for none, on a read', async () => {
        const requests = serve(() => json(200, []));

        await createApiClient().GET('/api/v1/rule-sets');

        expect(requests.map(path)).toEqual(['/api/v1/rule-sets']);
        expect(requests.map(token)).toEqual([null]);
    });

    it('fetches the token before the first change and keeps it', async () => {
        const requests = serve(meOr(() => json(201, {})));
        const api = createApiClient();

        await api.POST('/api/v1/rule-sets', { body: newRuleSet });
        await api.DELETE('/api/v1/rule-sets/{id}', { params: { path: { id: 'loan' } } });

        expect(requests.map(path)).toEqual([
            '/api/v1/me',
            '/api/v1/rule-sets',
            '/api/v1/rule-sets/loan',
        ]);
        expect(requests.map(token)).toEqual([null, 'token-1', 'token-1']);
    });

    it('fetches the token once for changes made at the same time', async () => {
        const requests = serve(meOr(() => json(201, {})));
        const api = createApiClient();

        await Promise.all([
            api.POST('/api/v1/rule-sets', { body: newRuleSet }),
            api.POST('/api/v1/rule-sets', { body: newRuleSet }),
        ]);

        expect(requests.filter(isMe)).toHaveLength(1);
    });

    it('takes the token from any read of /me', async () => {
        const requests = serve(meOr(() => json(201, {})));
        const api = createApiClient();

        const { data } = await api.GET('/api/v1/me');
        await api.POST('/api/v1/rule-sets', { body: newRuleSet });

        expect(data?.name).toBe('ann');
        expect(requests.map(token)).toEqual([null, 'token-1']);
    });

    it.each([400, 401])('fetches a new token after a change was answered %i', async (status) => {
        let tokens = 0;
        let changes = 0;
        const requests = serve((request) => {
            if (isMe(request)) {
                tokens += 1;
                return json(200, { ...me, antiforgeryToken: `token-${tokens}` });
            }
            changes += 1;
            return changes === 1 ? json(status, { type: 'request-invalid' }) : json(201, {});
        });
        const api = createApiClient();

        await expect(api.POST('/api/v1/rule-sets', { body: newRuleSet })).rejects.toThrow(ApiError);
        await api.POST('/api/v1/rule-sets', { body: newRuleSet });

        expect(requests.map(token)).toEqual([null, 'token-1', null, 'token-2']);
    });

    it('does not send the change when there is no token, and asks again next time', async () => {
        const requests = serve(() => json(401, { type: 'unauthorized', title: 'Unauthorized' }));
        const api = createApiClient();

        for (let attempt = 0; attempt < 2; attempt++) {
            await expect(api.POST('/api/v1/rule-sets', { body: newRuleSet })).rejects.toMatchObject(
                {
                    status: 401,
                    type: 'unauthorized',
                },
            );
        }

        expect(requests.map(path)).toEqual(['/api/v1/me', '/api/v1/me']);
    });
});

describe('errors', () => {
    const failure = (): Promise<unknown> =>
        createApiClient()
            .GET('/api/v1/rule-sets')
            .then(
                () => expect.fail('The call succeeded.'),
                (error: unknown) => error,
            );

    it('maps problem details, with their problems and the whole body', async () => {
        const problems = [
            { code: 'gate-min-inputs', severity: 'error', nodeId: 'n1', message: 'No.' },
        ];
        const body = {
            type: 'graph-invalid',
            title: 'The graph has errors.',
            status: 422,
            detail: 'Fix them.',
            problems,
            traceId: 't',
        };
        serve(() => json(422, body));

        const error = await failure();

        expect(error).toBeInstanceOf(ApiError);
        expect(error).toMatchObject({
            status: 422,
            type: 'graph-invalid',
            title: 'The graph has errors.',
            message: 'Fix them.',
            problems,
            body,
        });
    });

    it('has no problems when the body has none', async () => {
        serve(() => json(404, { type: 'not-found', title: 'Not found' }));

        expect(await failure()).toMatchObject({
            status: 404,
            message: 'Not found',
            problems: undefined,
        });
    });

    it.each([
        ['a page of a proxy', '<h1>Bad gateway</h1>'],
        ['nothing', ''],
        ['JSON that is not an object', 'null'],
    ])('maps an answer that is %s', async (_, text) => {
        serve(() => new Response(text, { status: 502 }));

        expect(await failure()).toMatchObject({
            status: 502,
            type: 'http-error',
            title: 'HTTP 502',
        });
    });

    it('maps a failed connection to status 0', async () => {
        vi.stubGlobal('fetch', () => Promise.reject(new TypeError('Failed to fetch')));

        expect(await failure()).toMatchObject({
            name: 'ApiError',
            status: 0,
            type: 'network-error',
        });
    });

    it('leaves an aborted call as it is', async () => {
        vi.stubGlobal('fetch', () => Promise.reject(new DOMException('Aborted.', 'AbortError')));

        expect(await failure()).toMatchObject({ name: 'AbortError' });
    });
});
