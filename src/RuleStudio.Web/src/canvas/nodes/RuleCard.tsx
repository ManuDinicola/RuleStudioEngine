import type { ReactNode } from 'react';
import { cn } from '@/lib/utils';

/** The inside of a condition or code rule card: type badge, name, and one line of detail. */
export function RuleCard({
    badge,
    badgeClass,
    name,
    aside,
    detail,
}: {
    badge: string;
    badgeClass: string;
    name: string;
    aside?: ReactNode;
    detail: string;
}) {
    return (
        <div className="flex h-full flex-col justify-center gap-1.5 px-3">
            <div className="flex items-center gap-2">
                <span
                    className={cn(
                        'rounded px-1.5 py-0.5 text-[11px] leading-none font-bold text-white',
                        badgeClass,
                    )}
                >
                    {badge}
                </span>
                <span className="truncate text-sm font-semibold" title={name}>
                    {name}
                </span>
                <span className="ml-auto flex shrink-0 items-center gap-1.5">{aside}</span>
            </div>
            <div className="truncate font-mono text-xs text-muted-foreground" title={detail}>
                {detail}
            </div>
        </div>
    );
}
