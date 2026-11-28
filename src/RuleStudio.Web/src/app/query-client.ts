import { MutationCache, QueryCache, QueryClient } from '@tanstack/react-query';
import { ApiError } from '@/api/api-error';
import { signInUrl } from './sign-in';

/** The app's query client. Any call answered 401 leaves for the sign-in. */
export function createQueryClient(
    redirect: (url: string) => void = (url) => {
        window.location.assign(url);
    },
): QueryClient {
    const onError = (error: unknown) => {
        if (error instanceof ApiError && error.status === 401) {
            redirect(signInUrl());
        }
    };
    return new QueryClient({
        queryCache: new QueryCache({ onError }),
        mutationCache: new MutationCache({ onError }),
        defaultOptions: {
            queries: {
                staleTime: 30_000,
                // The same call gets the same refusal: only failures of the host or the network are tried again.
                retry: (failures, error) =>
                    failures < 2 &&
                    !(error instanceof ApiError && error.status >= 400 && error.status < 500),
            },
        },
    });
}
