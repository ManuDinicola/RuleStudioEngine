import { useId, type ReactNode } from 'react';
import { Label } from '@/components/ui/label';

/** What a control needs to be tied to its field's label, hint and error. */
export interface FieldControl {
    id: string;
    'aria-invalid': boolean;
    'aria-describedby': string | undefined;
}

/** A labelled control with an optional hint and error, both read out with the control. */
export function Field({
    label,
    hint,
    error,
    children,
}: {
    label: string;
    hint?: string;
    error?: string;
    children: (control: FieldControl) => ReactNode;
}) {
    const id = useId();
    const hintId = `${id}-hint`;
    const errorId = `${id}-error`;
    const describedBy = [hint && hintId, error && errorId].filter(Boolean).join(' ');
    return (
        <div className="space-y-2">
            <Label htmlFor={id}>{label}</Label>
            {children({
                id,
                'aria-invalid': Boolean(error),
                'aria-describedby': describedBy === '' ? undefined : describedBy,
            })}
            {hint && (
                <p id={hintId} className="text-xs text-muted-foreground">
                    {hint}
                </p>
            )}
            {error && (
                <p id={errorId} className="text-sm text-destructive">
                    {error}
                </p>
            )}
        </div>
    );
}
