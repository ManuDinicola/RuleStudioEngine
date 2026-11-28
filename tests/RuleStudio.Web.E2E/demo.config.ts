// `npm run demo`: records the walkthrough of the demo video (docs/demo/README.md). Not part of `npm run e2e`.
import { defineConfig } from '@playwright/test';
import base from './playwright.config.ts';

export default defineConfig({
    ...base,
    testDir: './demo',
    timeout: 600_000,
    projects: [{ name: 'chromium' }],
    use: { ...base.use, trace: 'off', screenshot: 'off', video: 'off' },
});
