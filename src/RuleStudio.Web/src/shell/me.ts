import { useQuery } from '@tanstack/react-query';
import { createContext, useContext } from 'react';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import type { components } from '@/api/schema';

export type Me = components['schemas']['MeResponse'];

/** Who is signed in. Asked once; the shell shows its pages only when it is known. */
export function useMeQuery() {
    return useQuery({
        queryKey: ['me'],
        queryFn: async ({ signal }) => expectData(await api.GET('/api/v1/me', { signal })),
        staleTime: Infinity,
    });
}

export const MeContext = createContext<Me | undefined>(undefined);

/** The signed-in user and what they may do, inside the shell. */
export function useMe(): Me {
    const me = useContext(MeContext);
    if (!me) {
        throw new Error('useMe() needs the shell around it.');
    }
    return me;
}
