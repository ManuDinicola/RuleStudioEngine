import { fileURLToPath, URL } from 'node:url';
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

// Where `npm run dev` sends the calls the SPA makes to the Studio host.
const studio = process.env.STUDIO_API_URL ?? 'http://localhost:5000';

export default defineConfig({
    plugins: [react(), tailwindcss()],
    resolve: {
        alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
    },
    server: {
        // The host keeps its own prefixes; everything else is the SPA's.
        proxy: Object.fromEntries(
            ['/api', '/auth', '/openapi', '/health'].map((prefix) => [
                `^${prefix}(/|$|[?])`,
                studio,
            ]),
        ),
    },
    build: {
        // The Studio host serves the build. The folder is not committed.
        outDir: '../RuleStudio.Api/wwwroot',
        emptyOutDir: true,
        // Monaco's chunks, which are loaded only when a JSON editor is shown, are up to 4 MB. The entry chunk
        // should stay below Vite's usual 500 kB.
        chunkSizeWarningLimit: 4100,
    },
    test: {
        environment: 'jsdom',
        // An origin for relative addresses such as /api/v1/me.
        environmentOptions: { jsdom: { url: 'http://localhost/' } },
        setupFiles: ['./src/test/setup.ts'],
        restoreMocks: true,
    },
});
