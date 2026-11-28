import { vi } from 'vitest';

/** What React Flow needs from a browser and jsdom does not have. */
export function stubCanvas() {
    vi.stubGlobal(
        'ResizeObserver',
        class {
            observe = vi.fn();
            unobserve = vi.fn();
            disconnect = vi.fn();
        },
    );
}
