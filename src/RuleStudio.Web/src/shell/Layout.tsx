import { LogOutIcon, WorkflowIcon } from 'lucide-react';
import { Link, NavLink, Outlet } from 'react-router';
import { ApiError } from '@/api/api-error';
import { signInUrl } from '@/app/sign-in';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { strings } from '@/strings';
import { MeContext, useMeQuery, type Me } from './me';

const pages = [
    { to: '/', label: strings.nav.ruleSets },
    { to: '/conditions', label: strings.nav.conditions },
    { to: '/code-rules', label: strings.nav.codeRules },
    { to: '/audit', label: strings.nav.audit },
];

/** The frame of every page: skip link, brand, navigation, the user, and the page itself. */
export function Layout() {
    const me = useMeQuery();
    return (
        <div className="flex min-h-screen flex-col bg-muted/40">
            <a
                href="#main"
                className="sr-only rounded-md bg-primary px-4 py-2 text-sm text-primary-foreground focus:not-sr-only focus:absolute focus:top-2 focus:left-2 focus:z-50 focus:px-4 focus:py-2"
            >
                {strings.nav.skip}
            </a>
            <header className="border-b bg-background">
                <div className="mx-auto flex min-h-14 max-w-7xl flex-wrap items-center gap-x-8 gap-y-2 px-4 py-2 sm:px-6">
                    <Link to="/" className="flex items-center gap-2 rounded-md font-semibold">
                        <span className="flex size-7 items-center justify-center rounded-md bg-primary text-primary-foreground">
                            <WorkflowIcon className="size-4" aria-hidden="true" />
                        </span>
                        {strings.app.title}
                    </Link>
                    <nav aria-label={strings.nav.label}>
                        <ul className="flex flex-wrap gap-1">
                            {pages.map((page) => (
                                <li key={page.to}>
                                    <NavLink
                                        to={page.to}
                                        end={page.to === '/'}
                                        className={({ isActive }) =>
                                            cn(
                                                'block rounded-md px-3 py-1.5 text-sm font-medium transition-colors hover:bg-accent hover:text-foreground',
                                                isActive
                                                    ? 'bg-accent text-foreground'
                                                    : 'text-muted-foreground',
                                            )
                                        }
                                    >
                                        {page.label}
                                    </NavLink>
                                </li>
                            ))}
                        </ul>
                    </nav>
                    {me.data && <User me={me.data} />}
                </div>
            </header>
            <main id="main" tabIndex={-1} className="mx-auto w-full max-w-7xl px-4 py-8 sm:px-6">
                {me.data ? (
                    <MeContext value={me.data}>
                        <Outlet />
                    </MeContext>
                ) : me.error ? (
                    <NoUser error={me.error} retry={() => void me.refetch()} />
                ) : (
                    <p role="status" className="text-sm text-muted-foreground">
                        {strings.app.loading}
                    </p>
                )}
            </main>
        </div>
    );
}

function User({ me }: { me: Me }) {
    const role = me.canPublish ? 'publisher' : me.canEdit ? 'editor' : 'viewer';
    return (
        <div className="ml-auto flex items-center gap-3 text-sm">
            <span className="font-medium">{me.name}</span>
            <Badge variant="outline">{strings.roles[role]}</Badge>
            <Button asChild variant="ghost" size="sm">
                <a href="/auth/logout">
                    <LogOutIcon aria-hidden="true" />
                    {strings.session.signOut}
                </a>
            </Button>
        </div>
    );
}

function NoUser({ error, retry }: { error: Error; retry: () => void }) {
    // The query client is leaving for the sign-in already; the link is for when that does not happen.
    if (error instanceof ApiError && error.status === 401) {
        return (
            <div className="space-y-3">
                <p>{strings.session.signedOut}</p>
                <Button asChild>
                    <a href={signInUrl()}>{strings.session.signIn}</a>
                </Button>
            </div>
        );
    }
    return <ProblemAlert title={strings.session.failed} error={error} onRetry={retry} />;
}
