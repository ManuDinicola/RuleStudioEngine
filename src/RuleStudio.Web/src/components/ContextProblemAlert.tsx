import { ApiError } from '@/api/api-error';
import { asObject } from '@/conditions/schema-fields';
import { ProblemAlert } from './ProblemAlert';

/** Why something with a context did not work; also lists the members of a context the engine refused. */
export function ContextProblemAlert({ title, error }: { title: string; error: Error }) {
    const errors = error instanceof ApiError ? asObject(error.body)?.errors : undefined;
    return (
        <>
            <ProblemAlert title={title} error={error} />
            {Array.isArray(errors) && (
                <ul className="list-disc pl-5 text-sm text-destructive">
                    {(errors as { field?: string; message?: string }[]).map((one, index) => (
                        <li key={index}>
                            {one.field}: {one.message}
                        </li>
                    ))}
                </ul>
            )}
        </>
    );
}
