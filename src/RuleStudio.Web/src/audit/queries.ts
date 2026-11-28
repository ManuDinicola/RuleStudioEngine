import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';

export const auditPageSize = 50;

/** The filters and page of the audit log, as the address holds them. */
export interface AuditFilter {
    entityType: string;
    entityId: string;
    actor: string;
    /** `yyyy-mm-dd`, the first day included. */
    from: string;
    /** `yyyy-mm-dd`, the last day included. */
    to: string;
    page: number;
}

/** The audit events that match the filter, a page at a time. Empty filters do not filter. */
export function useAuditLog(filter: AuditFilter) {
    return useQuery({
        queryKey: ['audit', filter],
        queryFn: async ({ signal }) =>
            expectData(
                await api.GET('/api/v1/audit', {
                    params: {
                        query: {
                            entityType: filter.entityType || undefined,
                            entityId: filter.entityId || undefined,
                            actor: filter.actor || undefined,
                            from: filter.from ? `${filter.from}T00:00:00Z` : undefined,
                            to: filter.to ? `${filter.to}T23:59:59.999Z` : undefined,
                            page: filter.page,
                            pageSize: auditPageSize,
                        },
                    },
                    signal,
                }),
            ),
        placeholderData: keepPreviousData,
    });
}
