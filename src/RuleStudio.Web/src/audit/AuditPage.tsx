import { useSearchParams } from 'react-router';
import { Loading } from '@/components/Loading';
import { PageHeader } from '@/components/PageHeader';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { NativeSelect } from '@/components/ui/native-select';
import {
    Table,
    TableBody,
    TableCell,
    TableHead,
    TableHeader,
    TableRow,
} from '@/components/ui/table';
import { strings } from '@/strings';
import { auditPageSize, useAuditLog, type AuditFilter } from './queries';

const text = strings.audit;
const entityTypes = Object.keys(text.entityTypes);

/** Reads the filters and page from the address; anything unknown is left out. */
function filterFrom(params: URLSearchParams): AuditFilter {
    const page = Number(params.get('page'));
    const entityType = params.get('entityType') ?? '';
    return {
        entityType: entityTypes.includes(entityType) ? entityType : '',
        entityId: params.get('entityId') ?? '',
        actor: params.get('actor') ?? '',
        from: params.get('from') ?? '',
        to: params.get('to') ?? '',
        page: Number.isInteger(page) && page >= 1 ? page : 1,
    };
}

/** The audit log, newest first. The filters and the page live in the address, so they can be shared. */
export function AuditPage() {
    const [params, setParams] = useSearchParams();
    const filter = filterFrom(params);
    const audit = useAuditLog(filter);
    const pages = Math.max(1, Math.ceil((audit.data?.total ?? 0) / auditPageSize));
    const items = audit.data?.items ?? [];
    // Keyed by the address, so the form shows the filters that were applied.
    const search = params.toString();

    function apply(form: HTMLFormElement) {
        const next = new URLSearchParams();
        for (const [name, value] of new FormData(form)) {
            const trimmed = typeof value === 'string' ? value.trim() : '';
            if (trimmed !== '') {
                next.set(name, trimmed);
            }
        }
        setParams(next);
    }

    function goTo(page: number) {
        const next = new URLSearchParams(params);
        next.set('page', String(page));
        setParams(next);
    }

    return (
        <div className="space-y-6">
            <PageHeader title={strings.nav.audit} subtitle={text.subtitle} />
            <form
                key={search}
                aria-label={strings.nav.audit}
                className="grid gap-4 rounded-lg border bg-background p-4 shadow-xs sm:grid-cols-2 lg:grid-cols-5"
                onSubmit={(event) => {
                    event.preventDefault();
                    apply(event.currentTarget);
                }}
            >
                <div className="space-y-2">
                    <Label htmlFor="audit-entity-type">{text.filters.entityType}</Label>
                    <NativeSelect
                        id="audit-entity-type"
                        name="entityType"
                        defaultValue={filter.entityType}
                    >
                        <option value="">{text.filters.allTypes}</option>
                        {entityTypes.map((type) => (
                            <option key={type} value={type}>
                                {text.entityTypes[type]}
                            </option>
                        ))}
                    </NativeSelect>
                </div>
                <div className="space-y-2">
                    <Label htmlFor="audit-entity-id">{text.filters.entityId}</Label>
                    <Input
                        id="audit-entity-id"
                        name="entityId"
                        maxLength={200}
                        defaultValue={filter.entityId}
                    />
                </div>
                <div className="space-y-2">
                    <Label htmlFor="audit-actor">{text.filters.actor}</Label>
                    <Input id="audit-actor" name="actor" defaultValue={filter.actor} />
                </div>
                <div className="space-y-2">
                    <Label htmlFor="audit-from">{text.filters.from}</Label>
                    <Input id="audit-from" name="from" type="date" defaultValue={filter.from} />
                </div>
                <div className="space-y-2">
                    <Label htmlFor="audit-to">{text.filters.to}</Label>
                    <Input id="audit-to" name="to" type="date" defaultValue={filter.to} />
                </div>
                <div className="flex items-end sm:col-span-2 lg:col-span-5 lg:justify-end">
                    <Button type="submit">{text.apply}</Button>
                </div>
            </form>
            {audit.error && (
                <ProblemAlert
                    title={text.loadFailed}
                    error={audit.error}
                    onRetry={() => void audit.refetch()}
                />
            )}
            {audit.isPending && <Loading />}
            {audit.data && items.length === 0 && (
                <p className="rounded-lg border border-dashed bg-background px-6 py-12 text-center text-sm text-muted-foreground">
                    {text.empty}
                </p>
            )}
            {audit.data && items.length > 0 && (
                <div className="overflow-x-auto rounded-lg border bg-background shadow-xs">
                    <Table aria-label={strings.nav.audit}>
                        <TableHeader className="bg-muted/50">
                            <TableRow>
                                <TableHead className="px-4">{text.columns.time}</TableHead>
                                <TableHead className="px-4">{text.columns.user}</TableHead>
                                <TableHead className="px-4">{text.columns.action}</TableHead>
                                <TableHead className="px-4">{text.columns.entity}</TableHead>
                                <TableHead className="px-4">{text.columns.version}</TableHead>
                                <TableHead className="px-4">{text.columns.details}</TableHead>
                            </TableRow>
                        </TableHeader>
                        <TableBody>
                            {items.map((event) => (
                                <TableRow key={event.id}>
                                    <TableCell className="px-4 py-3 align-top whitespace-nowrap">
                                        <time dateTime={event.occurredAt}>
                                            {strings.format.dateTime(event.occurredAt)}
                                        </time>
                                    </TableCell>
                                    <TableCell className="px-4 py-3 align-top">
                                        {event.actor}
                                    </TableCell>
                                    <TableCell className="px-4 py-3 align-top">
                                        {event.action}
                                    </TableCell>
                                    <TableCell className="px-4 py-3 align-top">
                                        <div>
                                            {text.entityTypes[event.entityType] ?? event.entityType}
                                        </div>
                                        <code className="text-xs break-all text-muted-foreground">
                                            {event.entityId}
                                        </code>
                                    </TableCell>
                                    <TableCell className="px-4 py-3 align-top">
                                        {event.entityVersion == null
                                            ? strings.common.none
                                            : text.version(event.entityVersion)}
                                    </TableCell>
                                    <TableCell className="px-4 py-3 align-top whitespace-normal">
                                        {event.details == null ? (
                                            strings.common.none
                                        ) : (
                                            <code className="text-xs break-all">
                                                {JSON.stringify(event.details)}
                                            </code>
                                        )}
                                    </TableCell>
                                </TableRow>
                            ))}
                        </TableBody>
                    </Table>
                </div>
            )}
            {audit.data && items.length > 0 && (
                <nav
                    aria-label={strings.nav.audit}
                    className="flex items-center justify-between gap-4 text-sm"
                >
                    <Button
                        variant="outline"
                        size="sm"
                        disabled={filter.page <= 1}
                        onClick={() => {
                            goTo(filter.page - 1);
                        }}
                    >
                        {text.previous}
                    </Button>
                    <span>{text.pageOf(filter.page, pages)}</span>
                    <Button
                        variant="outline"
                        size="sm"
                        disabled={filter.page >= pages}
                        onClick={() => {
                            goTo(filter.page + 1);
                        }}
                    >
                        {text.next}
                    </Button>
                </nav>
            )}
        </div>
    );
}
