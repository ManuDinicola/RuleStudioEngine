import { useEffect, useState } from 'react';
import { ApiError } from '@/api/api-error';
import { api } from '@/api/client';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';

type Session =
    | { state: 'loading' }
    | { state: 'signed-in'; name: string }
    | { state: 'signed-out' }
    | { state: 'failed'; reason: string };

/** The start of the SPA: who is signed in. The shell and its pages follow. */
export function App() {
    const session = useSession();
    return (
        <main className="mx-auto max-w-3xl space-y-4 p-6">
            <h1 className="text-2xl font-semibold">{strings.app.title}</h1>
            <SessionStatus session={session} />
        </main>
    );
}

function useSession(): Session {
    const [session, setSession] = useState<Session>({ state: 'loading' });
    useEffect(() => {
        const abort = new AbortController();
        api.GET('/api/v1/me', { signal: abort.signal }).then(
            ({ data }) => {
                if (data) {
                    setSession({ state: 'signed-in', name: data.name });
                }
            },
            (error: unknown) => {
                if (abort.signal.aborted) {
                    return;
                }
                setSession(
                    error instanceof ApiError && error.status === 401
                        ? { state: 'signed-out' }
                        : {
                              state: 'failed',
                              reason: error instanceof Error ? error.message : String(error),
                          },
                );
            },
        );
        return () => {
            abort.abort();
        };
    }, []);
    return session;
}

function SessionStatus({ session }: { session: Session }) {
    switch (session.state) {
        case 'loading':
            return <p role="status">{strings.app.loading}</p>;
        case 'signed-in':
            return <p>{strings.session.signedInAs(session.name)}</p>;
        case 'signed-out': {
            const returnUrl = encodeURIComponent(window.location.pathname);
            return (
                <div className="space-y-2">
                    <p>{strings.session.signedOut}</p>
                    <Button asChild>
                        <a href={`/auth/login?returnUrl=${returnUrl}`}>{strings.session.signIn}</a>
                    </Button>
                </div>
            );
        }
        case 'failed':
            return (
                <Alert variant="destructive">
                    <AlertTitle>{strings.session.failed}</AlertTitle>
                    <AlertDescription>{session.reason}</AlertDescription>
                </Alert>
            );
    }
}
