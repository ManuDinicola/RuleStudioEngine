import { LockIcon } from 'lucide-react';
import { Loading } from '@/components/Loading';
import { PageHeader } from '@/components/PageHeader';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Badge } from '@/components/ui/badge';
import {
    Table,
    TableBody,
    TableCell,
    TableHead,
    TableHeader,
    TableRow,
} from '@/components/ui/table';
import { useContextSchemas } from '@/rule-sets/queries';
import { strings } from '@/strings';
import { parametersIn } from './parameters';
import { useCodeRules } from './queries';

const text = strings.codeRules;

/** The C# rules of the engine, to read only. */
export function CodeRulesPage() {
    const rules = useCodeRules();
    // Only for the names: without them the ids are shown.
    const schemas = useContextSchemas();
    return (
        <div className="space-y-6">
            <PageHeader title={strings.nav.codeRules} subtitle={text.subtitle} />
            {rules.error && (
                <ProblemAlert
                    title={text.loadFailed}
                    error={rules.error}
                    onRetry={() => void rules.refetch()}
                />
            )}
            {rules.isPending && <Loading />}
            {rules.data?.length === 0 && (
                <p className="text-sm text-muted-foreground">{text.empty}</p>
            )}
            {rules.data && rules.data.length > 0 && (
                <div className="overflow-hidden rounded-lg border bg-background shadow-xs">
                    <Table aria-label={strings.nav.codeRules}>
                        <TableHeader className="bg-muted/50">
                            <TableRow>
                                <TableHead className="px-4">{text.columns.rule}</TableHead>
                                <TableHead className="px-4">{text.columns.description}</TableHead>
                                <TableHead className="px-4">{text.columns.contextSchema}</TableHead>
                                <TableHead className="px-4">{text.columns.parameters}</TableHead>
                                <TableHead className="px-4">{text.columns.usedBy}</TableHead>
                            </TableRow>
                        </TableHeader>
                        <TableBody>
                            {rules.data.map((rule) => {
                                const parameters = parametersIn(rule.parameterSchema);
                                return (
                                    <TableRow key={rule.id}>
                                        <th
                                            scope="row"
                                            className="px-4 py-3 text-left align-top font-normal"
                                        >
                                            <div className="flex items-center gap-2 font-medium">
                                                <LockIcon
                                                    role="img"
                                                    aria-label={text.locked}
                                                    className="size-3.5 shrink-0 text-muted-foreground"
                                                />
                                                {rule.displayName}
                                                {rule.deprecated && (
                                                    <Badge
                                                        variant="outline"
                                                        className="border-amber-500 bg-amber-50 text-amber-900"
                                                    >
                                                        {text.deprecated}
                                                    </Badge>
                                                )}
                                            </div>
                                            <div className="font-mono text-xs text-muted-foreground">
                                                {rule.id}
                                            </div>
                                        </th>
                                        <TableCell className="px-4 py-3 align-top whitespace-normal">
                                            {rule.description}
                                        </TableCell>
                                        <TableCell className="px-4 py-3 align-top">
                                            {schemas.data?.find(
                                                (schema) => schema.id === rule.contextSchema,
                                            )?.name ?? rule.contextSchema}
                                        </TableCell>
                                        <TableCell className="px-4 py-3 align-top">
                                            {parameters.length === 0 ? (
                                                <span className="text-muted-foreground">
                                                    {text.noParameters}
                                                </span>
                                            ) : (
                                                <ul>
                                                    {parameters.map((parameter) => (
                                                        <li key={parameter.name}>
                                                            <code>{parameter.name}</code>
                                                            <span className="text-muted-foreground">
                                                                {' '}
                                                                {text.parameterType(
                                                                    parameter.type,
                                                                    parameter.required,
                                                                )}
                                                            </span>
                                                        </li>
                                                    ))}
                                                </ul>
                                            )}
                                        </TableCell>
                                        <TableCell className="px-4 py-3 align-top">
                                            {strings.ruleSets.count(rule.usedBy)}
                                        </TableCell>
                                    </TableRow>
                                );
                            })}
                        </TableBody>
                    </Table>
                </div>
            )}
        </div>
    );
}
