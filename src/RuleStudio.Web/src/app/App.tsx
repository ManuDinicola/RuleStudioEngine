import { QueryClientProvider, type QueryClient } from '@tanstack/react-query';
import { RouterProvider, type RouterProviderProps } from 'react-router';

export function App({
    queryClient,
    router,
}: {
    queryClient: QueryClient;
    router: RouterProviderProps['router'];
}) {
    return (
        <QueryClientProvider client={queryClient}>
            <RouterProvider router={router} />
        </QueryClientProvider>
    );
}
