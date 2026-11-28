// What a test does to the stack itself: asks the engine, changes the database, restarts a service, reads the logs.
import { expect, type APIRequestContext } from '@playwright/test';
import { execFileSync } from 'node:child_process';
import { composeArgs, composeEnv, repositoryRoot, urls, waitUntilReady } from './env.mjs';

function compose(args: string[], input?: string): string {
    return execFileSync('docker', composeArgs(...args), {
        cwd: repositoryRoot,
        env: composeEnv(),
        input,
        encoding: 'utf8',
        stdio: ['pipe', 'pipe', 'pipe'],
        maxBuffer: 64 * 1024 * 1024,
    });
}

/** Runs SQL as the database administrator. */
export const sql = (statement: string): string =>
    compose(
        [
            'exec',
            '-T',
            'db',
            'psql',
            '-U',
            'postgres',
            '-d',
            'rules',
            '-v',
            'ON_ERROR_STOP=1',
            '-tA',
        ],
        statement,
    );

export async function restartEngine(): Promise<void> {
    compose(['restart', 'engine']);
    await waitUntilReady(urls.engine, 60);
}

export const serviceLogs = (): string =>
    compose(['logs', '--no-color', 'studio', 'studio-four-eyes', 'engine']);

export const evaluate = (http: APIRequestContext, ruleSetId: string, context: unknown) =>
    http.post(`${urls.engine}/api/v1/evaluations`, { data: { ruleSetId, context } });

/** Waits, five seconds at most (SPEC 2 section 14), until the engine serves this version. */
export async function engineServes(
    http: APIRequestContext,
    ruleSetId: string,
    version: number,
    context: unknown,
): Promise<number> {
    const started = Date.now();
    await expect
        .poll(
            async () => {
                const answer = await evaluate(http, ruleSetId, context);
                return answer.ok()
                    ? ((await answer.json()) as { ruleSetVersion: number }).ruleSetVersion
                    : answer.status();
            },
            { timeout: 5000, intervals: [100, 200, 200] },
        )
        .toBe(version);
    return Date.now() - started;
}
