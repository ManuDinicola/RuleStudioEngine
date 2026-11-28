// Where the stack under test is. run.mjs and the tests read the same variables, with the same defaults.
import { fileURLToPath } from 'node:url';

export const project = process.env.E2E_PROJECT ?? 'rulestudio-e2e';

export const ports = {
    studio: process.env.STUDIO_PORT ?? '15300',
    fourEyes: process.env.FOUR_EYES_PORT ?? '15301',
    engine: process.env.ENGINE_PORT ?? '18300',
};

export const urls = {
    studio: `http://127.0.0.1:${ports.studio}`,
    fourEyes: `http://127.0.0.1:${ports.fourEyes}`,
    engine: `http://127.0.0.1:${ports.engine}`,
};

export const repositoryRoot = fileURLToPath(new URL('../../..', import.meta.url));

/** The arguments of `docker` for the stack under test. */
export const composeArgs = (...args) => [
    'compose',
    '--project-name',
    project,
    '--file',
    'docker-compose.yml',
    '--file',
    'tests/RuleStudio.Web.E2E/compose.e2e.yml',
    ...args,
];

export const composeEnv = () => ({
    ...process.env,
    E2E_PROJECT: project,
    STUDIO_PORT: ports.studio,
    FOUR_EYES_PORT: ports.fourEyes,
    ENGINE_PORT: ports.engine,
});

/** Waits until a service answers 200 on /health/ready. */
export async function waitUntilReady(url, seconds = 180) {
    const until = Date.now() + seconds * 1000;
    for (;;) {
        try {
            const answer = await fetch(`${url}/health/ready`, {
                signal: AbortSignal.timeout(2000),
            });
            if (answer.ok) {
                return;
            }
        } catch {
            // Not listening yet.
        }
        if (Date.now() > until) {
            throw new Error(`${url} was not ready after ${String(seconds)} s`);
        }
        await new Promise((resolve) => setTimeout(resolve, 500));
    }
}
