// `npm run screenshots`: takes the pictures of the user guide. Not part of `npm run e2e`.
import { defineConfig } from '@playwright/test';
import base from './playwright.config.ts';

export default defineConfig({
    ...base,
    testDir: './screenshots',
    projects: base.projects?.filter((project) => project.name === 'chromium'),
});
