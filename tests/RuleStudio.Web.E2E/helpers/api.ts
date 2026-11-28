// Sets up what a test needs through the Studio API, so that the test itself can be about the screen.
import { expect, request, type APIRequestContext, type APIResponse } from '@playwright/test';
import { urls } from './env.mjs';
import type { Graph } from './graphs.ts';

export interface Clause {
    field: string;
    operator: string;
    value?: unknown;
}

export class StudioApi {
    private constructor(
        private readonly http: APIRequestContext,
        readonly token: string,
    ) {}

    static async as(user: string, role: string, baseURL: string = urls.studio): Promise<StudioApi> {
        const http = await request.newContext({
            baseURL,
            extraHTTPHeaders: { 'X-Dev-User': user, 'X-Dev-Roles': role },
        });
        const me = await http.get('/api/v1/me');
        expect(me.status()).toBe(200);
        const { antiforgeryToken } = (await me.json()) as { antiforgeryToken: string };
        return new StudioApi(http, antiforgeryToken);
    }

    dispose(): Promise<void> {
        return this.http.dispose();
    }

    get(path: string): Promise<APIResponse> {
        return this.http.get(path);
    }

    send(
        method: string,
        path: string,
        body?: unknown,
        headers: Record<string, string> = {},
    ): Promise<APIResponse> {
        return this.http.fetch(path, {
            method,
            data: body === undefined ? undefined : JSON.stringify(body),
            headers: {
                'X-XSRF-TOKEN': this.token,
                ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
                ...headers,
            },
        });
    }

    async json<T>(path: string): Promise<T> {
        const answer = await this.get(path);
        expect(answer.status(), `GET ${path}`).toBe(200);
        return (await answer.json()) as T;
    }

    private async expect<T>(
        status: number,
        method: string,
        path: string,
        body?: unknown,
        headers?: Record<string, string>,
    ): Promise<T> {
        const answer = await this.send(method, path, body, headers);
        const text = await answer.text();
        expect(answer.status(), `${method} ${path}: ${text}`).toBe(status);
        return (text === '' ? undefined : JSON.parse(text)) as T;
    }

    async createRuleSet(id: string, name = id): Promise<void> {
        await this.expect(201, 'POST', '/api/v1/rule-sets', {
            id,
            name,
            description: 'Made by the end-to-end tests. Fictitious.',
            contextSchema: 'loan-application',
        });
    }

    async draft(id: string): Promise<{ graph: Graph; etag: string }> {
        const answer = await this.get(`/api/v1/rule-sets/${id}/draft`);
        expect(answer.status()).toBe(200);
        const etag = answer.headers().etag ?? '';
        expect(etag, `ETag of the draft of ${id}`).not.toBe('');
        return { graph: ((await answer.json()) as { graph: Graph }).graph, etag };
    }

    /** Stores the graph as the draft and answers its new entity tag. */
    async saveDraft(id: string, graph: Graph): Promise<string> {
        const { etag } = await this.draft(id);
        const answer = await this.send('PUT', `/api/v1/rule-sets/${id}/draft`, graph, {
            'If-Match': etag,
        });
        expect(answer.status(), await answer.text()).toBe(200);
        return answer.headers().etag ?? '';
    }

    addTestCase(
        id: string,
        name: string,
        context: unknown,
        expectedDecision: boolean,
    ): Promise<{ id: string }> {
        return this.expect(201, 'POST', `/api/v1/rule-sets/${id}/test-cases`, {
            name,
            context,
            expectedDecision,
        });
    }

    async publish(id: string, comment = 'Published by the tests'): Promise<number> {
        const { etag } = await this.draft(id);
        const { version } = await this.expect<{ version: number }>(
            201,
            'POST',
            `/api/v1/rule-sets/${id}/publish`,
            { draftEtag: etag, comment },
        );
        return version;
    }

    /** A rule set with a saved draft. */
    async ruleSet(id: string, graph: Graph, name = id): Promise<void> {
        await this.createRuleSet(id, name);
        await this.saveDraft(id, graph);
    }

    async createCondition(id: string, clauses: Clause[], name = id): Promise<void> {
        await this.expect(201, 'POST', '/api/v1/conditions', {
            id,
            name,
            contextSchema: 'loan-application',
            match: 'all',
            clauses,
        });
    }
}
