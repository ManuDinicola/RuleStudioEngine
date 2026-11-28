import { render } from '@testing-library/react';
import { createMemoryRouter } from 'react-router';
import { vi } from 'vitest';
import { App } from '@/app/App';
import { createQueryClient } from '@/app/query-client';
import { routes } from '@/app/routes';

/** The whole SPA at an address, with a router in memory and a recorded sign-in redirect. */
export function renderApp(path = '/') {
    const redirect = vi.fn<(url: string) => void>();
    const queryClient = createQueryClient(redirect);
    queryClient.setDefaultOptions({ queries: { retry: false } });
    const router = createMemoryRouter(routes, { initialEntries: [path] });
    render(<App queryClient={queryClient} router={router} />);
    return { router, redirect, queryClient };
}
