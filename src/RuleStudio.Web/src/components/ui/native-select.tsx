import * as React from 'react';
import { ChevronDownIcon } from 'lucide-react';
import { cn } from '@/lib/utils';

/** The browser's own select, styled like the inputs: keyboard and screen reader support come with it. */
function NativeSelect({ className, ...props }: React.ComponentProps<'select'>) {
    return (
        <div className={cn('relative', className)}>
            <select
                data-slot="native-select"
                className="h-9 w-full appearance-none rounded-md border border-input bg-background py-1 pr-9 pl-3 text-sm shadow-xs outline-none focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50 disabled:cursor-not-allowed disabled:opacity-50 aria-invalid:border-destructive aria-invalid:ring-destructive/20"
                {...props}
            />
            <ChevronDownIcon
                aria-hidden="true"
                className="pointer-events-none absolute top-1/2 right-3 size-4 -translate-y-1/2 opacity-50"
            />
        </div>
    );
}

export { NativeSelect };
