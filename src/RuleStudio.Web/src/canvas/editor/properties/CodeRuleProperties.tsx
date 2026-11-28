import type { RJSFSchema } from '@rjsf/utils';
import { LockIcon, TriangleAlertIcon } from 'lucide-react';
import type { EditorStore } from '@/canvas/editor/store';
import type { CodeRule, GraphNode } from '@/canvas/types';
import { parameterNames } from '@/catalog/parameters';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { strings } from '@/strings';
import { ParameterForm } from './ParameterForm';

const text = strings.properties;

/** A C# rule: what it is, and its parameters, which are all that can be edited. */
export function CodeRuleProperties({
    node,
    rule,
    store,
}: {
    node: GraphNode;
    /** Missing while the catalog is read, and for a rule the engine no longer has. */
    rule: CodeRule | undefined;
    store: EditorStore;
}) {
    return (
        <>
            {rule?.deprecated && (
                <Alert className="border-amber-600 text-amber-900">
                    <TriangleAlertIcon aria-hidden="true" />
                    <AlertDescription className="text-amber-900">
                        {text.deprecated}
                    </AlertDescription>
                </Alert>
            )}
            <dl className="space-y-2 text-sm">
                <div>
                    <dt className="text-xs text-muted-foreground">{text.id}</dt>
                    <dd className="font-mono text-xs break-all">{node.rule}</dd>
                </div>
                {rule && (
                    <>
                        <div>
                            <dt className="text-xs text-muted-foreground">{text.description}</dt>
                            <dd>{rule.description}</dd>
                        </div>
                        <div>
                            <dt className="text-xs text-muted-foreground">{text.contextSchema}</dt>
                            <dd className="font-mono text-xs">{rule.contextSchema}</dd>
                        </div>
                    </>
                )}
            </dl>
            <p className="flex items-start gap-1.5 text-sm text-muted-foreground">
                <LockIcon aria-hidden="true" className="mt-0.5 size-3.5 shrink-0" />
                {text.locked}
            </p>
            <div className="space-y-2">
                <h4 className="text-sm font-semibold">{text.parameters}</h4>
                {!rule ? (
                    <p className="text-sm text-muted-foreground">{text.unknownRule}</p>
                ) : parameterNames(rule.parameterSchema).length === 0 ? (
                    <p className="text-sm text-muted-foreground">{text.noParameters}</p>
                ) : (
                    <ParameterForm
                        id={`parameters-${node.id}`}
                        schema={rule.parameterSchema as RJSFSchema}
                        parameters={node.parameters ?? undefined}
                        onChange={(parameters, field) => {
                            store.getState().setParameters(node.id, parameters, field);
                        }}
                    />
                )}
            </div>
        </>
    );
}
