import { lazy, Suspense } from 'react';
import { Loading } from '@/components/Loading';
import { cn } from '@/lib/utils';
import { strings } from '@/strings';

export interface JsonEditorProps {
    /** What the text box is called. */
    label: string;
    value: string;
    /** The JSON schema the text is checked against and completed from. */
    schema?: unknown;
    onChange: (value: string) => void;
}

// Monaco is large: it is loaded when an editor is first shown.
const MonacoJsonEditor = lazy(() => import('./MonacoJsonEditor'));

/** A JSON editor (Monaco). The class name sets its height. */
export function JsonEditor({ className, ...props }: JsonEditorProps & { className: string }) {
    return (
        <div className="space-y-1">
            <div className={cn('rounded-md border bg-background', className)}>
                <Suspense fallback={<Loading />}>
                    <MonacoJsonEditor {...props} />
                </Suspense>
            </div>
            <p className="text-xs text-muted-foreground">{strings.jsonEditor.tabHint}</p>
        </div>
    );
}
