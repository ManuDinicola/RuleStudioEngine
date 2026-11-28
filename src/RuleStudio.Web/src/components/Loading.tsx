import { strings } from '@/strings';

export function Loading() {
    return (
        <p role="status" className="text-sm text-muted-foreground">
            {strings.app.loading}
        </p>
    );
}
