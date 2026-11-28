import { useId } from 'react';
import { strings } from '@/strings';

/** The formula of a rule set, below its diagram. */
export function Formula({ text }: { text: string }) {
    const id = useId();
    return (
        <section aria-labelledby={id} className="space-y-1 border-t px-4 py-3">
            <h2
                id={id}
                className="text-xs font-semibold tracking-wide text-muted-foreground uppercase"
            >
                {strings.ruleSet.formula}
            </h2>
            <p className="font-mono text-sm break-words">{text}</p>
        </section>
    );
}
