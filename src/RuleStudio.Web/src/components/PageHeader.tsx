import { useEffect, type ReactNode } from 'react';
import { strings } from '@/strings';

/** The heading of a page, which also names the browser tab, with the page's main actions beside it. */
export function PageHeader({
    title,
    subtitle,
    children,
}: {
    title: string;
    subtitle?: string;
    children?: ReactNode;
}) {
    useEffect(() => {
        document.title = strings.app.documentTitle(title);
    }, [title]);
    return (
        <div className="flex flex-wrap items-end justify-between gap-4">
            <div className="space-y-1">
                <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
                {subtitle && <p className="text-sm text-muted-foreground">{subtitle}</p>}
            </div>
            {children}
        </div>
    );
}
