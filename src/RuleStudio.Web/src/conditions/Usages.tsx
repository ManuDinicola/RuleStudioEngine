import { Link } from 'react-router';
import { Loading } from '@/components/Loading';
import { ProblemAlert } from '@/components/ProblemAlert';
import {
    Table,
    TableBody,
    TableCell,
    TableHead,
    TableHeader,
    TableRow,
} from '@/components/ui/table';
import { strings } from '@/strings';
import { useConditionUsages } from './queries';

const text = strings.conditions.usages;

/** Which rule sets use which version of a condition. */
export function Usages({ conditionId }: { conditionId: string }) {
    const usages = useConditionUsages(conditionId);
    return (
        <section aria-labelledby="condition-usages" className="space-y-2">
            <h3 id="condition-usages" className="font-semibold">
                {text.title}
            </h3>
            {usages.error && (
                <ProblemAlert
                    title={text.failed}
                    error={usages.error}
                    onRetry={() => void usages.refetch()}
                />
            )}
            {usages.isPending && <Loading />}
            {usages.data?.length === 0 && (
                <p className="text-sm text-muted-foreground">{text.none}</p>
            )}
            {usages.data && usages.data.length > 0 && (
                <Table aria-label={text.title}>
                    <TableHeader>
                        <TableRow>
                            <TableHead>{text.ruleSet}</TableHead>
                            <TableHead>{text.ruleSetVersion}</TableHead>
                            <TableHead>{text.status}</TableHead>
                            <TableHead>{text.conditionVersion}</TableHead>
                        </TableRow>
                    </TableHeader>
                    <TableBody>
                        {usages.data.map((usage) => (
                            <TableRow
                                key={`${usage.ruleSetId}:${String(usage.version)}:${String(usage.conditionVersion)}`}
                            >
                                <TableCell>
                                    <Link
                                        to={`/rule-sets/${usage.ruleSetId}`}
                                        className="underline underline-offset-4"
                                    >
                                        {usage.ruleSetName}
                                    </Link>
                                </TableCell>
                                <TableCell>
                                    {usage.version === null
                                        ? strings.common.none
                                        : strings.ruleSets.version(usage.version)}
                                </TableCell>
                                <TableCell>{usage.status}</TableCell>
                                <TableCell>
                                    {strings.ruleSets.version(usage.conditionVersion)}
                                </TableCell>
                            </TableRow>
                        ))}
                    </TableBody>
                </Table>
            )}
        </section>
    );
}
