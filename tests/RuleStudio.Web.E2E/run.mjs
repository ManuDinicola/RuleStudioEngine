// Starts a docker compose stack of its own, runs Playwright against it and removes it with its data.
//
//   npm run e2e                      everything
//   npm run e2e -- --grep Viewer     arguments go to `playwright test`
//
// Variables: E2E_PROJECT, STUDIO_PORT, FOUR_EYES_PORT, ENGINE_PORT (see helpers/env.mjs);
//            KEEP=1 leaves the stack running; REUSE=1 uses a stack that KEEP=1 left, without building;
//            E2E_VIDEO=1 records a video of every test.
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import {
    composeArgs,
    composeEnv,
    project,
    repositoryRoot,
    urls,
    waitUntilReady,
} from './helpers/env.mjs';

const here = fileURLToPath(new URL('.', import.meta.url));
const reuse = process.env.REUSE === '1';
const keep = process.env.KEEP === '1';

function compose(...args) {
    return spawnSync('docker', composeArgs(...args), {
        cwd: repositoryRoot,
        env: composeEnv(),
        stdio: 'inherit',
    }).status;
}

if (!reuse) {
    // The stack is removed afterwards with its data, so it must not be one that was already there.
    const existing = spawnSync(
        'docker',
        ['ps', '--all', '--quiet', '--filter', `label=com.docker.compose.project=${project}`],
        { encoding: 'utf8' },
    );
    if (existing.status !== 0 || existing.stdout.trim() !== '') {
        console.error(
            `The compose project "${project}" exists, or docker does not answer. Use REUSE=1, another E2E_PROJECT, or remove it.`,
        );
        process.exit(1);
    }
}

let status = 1;
try {
    if (!reuse) {
        // Everything is built before anything starts: the second Studio uses the first one's image.
        if (compose('build', '--quiet') !== 0 || compose('up', '--detach', '--quiet-pull') !== 0) {
            throw new Error('docker compose did not start the stack');
        }
    }
    await Promise.all(Object.values(urls).map((url) => waitUntilReady(url)));
    status =
        spawnSync(
            process.execPath,
            ['node_modules/@playwright/test/cli.js', 'test', ...process.argv.slice(2)],
            { cwd: here, env: composeEnv(), stdio: 'inherit' },
        ).status ?? 1;
    if (status !== 0) {
        compose('logs', '--no-color', '--tail', '40', 'studio', 'engine');
    }
} catch (error) {
    console.error(error);
} finally {
    if (!keep && !reuse) {
        compose('down', '--volumes', '--remove-orphans', '--rmi', 'local');
    }
}
process.exit(status);
