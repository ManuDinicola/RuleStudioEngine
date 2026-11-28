import '@testing-library/jest-dom/vitest';
import { cleanup, configure } from '@testing-library/react';
import { afterEach, vi } from 'vitest';

// Monaco needs a real browser.
vi.mock('@/components/json-editor/MonacoJsonEditor', () => import('./json-editor'));

// The first editor test of a file also waits for the lazy editor chunk to be built.
configure({ asyncUtilTimeout: 3000 });

afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
});
