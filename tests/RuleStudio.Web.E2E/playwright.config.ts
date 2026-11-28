import { existsSync } from 'node:fs';
import { defineConfig, devices, type Project } from '@playwright/test';
import { urls } from './helpers/env.mjs';

const viewport = { width: 1440, height: 900 };

const projects: Project[] = [{ name: 'chromium', use: { ...devices['Desktop Chrome'], viewport } }];

const edgeInstalled = [
    'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
    'C:/Program Files/Microsoft/Edge/Application/msedge.exe',
    '/usr/bin/microsoft-edge',
    '/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge',
].some((path) => existsSync(path));

if (edgeInstalled) {
    projects.push({
        name: 'edge',
        use: { ...devices['Desktop Edge'], viewport, channel: 'msedge' },
    });
}

export default defineConfig({
    testDir: './specs',
    // One at a time: the tests share one stack, and one of them restarts the engine.
    workers: 1,
    fullyParallel: false,
    retries: 0,
    forbidOnly: !!process.env.CI,
    timeout: 90_000,
    expect: { timeout: 10_000 },
    reporter: [['line'], ['html', { open: 'never' }]],
    use: {
        baseURL: urls.studio,
        actionTimeout: 15_000,
        trace: 'retain-on-failure',
        screenshot: 'only-on-failure',
        video: process.env.E2E_VIDEO === '1' ? 'on' : 'off',
    },
    projects,
});
