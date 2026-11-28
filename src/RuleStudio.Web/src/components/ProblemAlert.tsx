import { CircleAlertIcon } from 'lucide-react';
import { ApiError } from '@/api/api-error';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';

/** Why something did not work: the problem the host answered, with the problems of a graph if it lists them. */
export function ProblemAlert({
    error,
    title = strings.problem.title,
    onRetry,
}: {
    error: unknown;
    title?: string;
    onRetry?: () => void;
}) {
    const problems = error instanceof ApiError ? error.problems : undefined;
    return (
        <Alert variant="destructive" className="bg-background">
            <CircleAlertIcon aria-hidden="true" />
            <AlertTitle className="line-clamp-none">{title}</AlertTitle>
            <AlertDescription>
                <p>{message(error)}</p>
                {problems && problems.length > 0 && (
                    <ul className="list-disc pl-5">
                        {problems.map((problem, index) => (
                            <li key={index}>{problem.message}</li>
                        ))}
                    </ul>
                )}
                {onRetry && (
                    <Button variant="outline" size="sm" className="mt-2" onClick={onRetry}>
                        {strings.common.retry}
                    </Button>
                )}
            </AlertDescription>
        </Alert>
    );
}

function message(error: unknown): string {
    if (error instanceof ApiError && error.status === 0) {
        return strings.problem.network;
    }
    return error instanceof Error ? error.message : String(error);
}
