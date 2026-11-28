import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import { Loading } from '@/components/Loading';
import { PageHeader } from '@/components/PageHeader';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import {
    Table,
    TableBody,
    TableCell,
    TableHead,
    TableHeader,
    TableRow,
} from '@/components/ui/table';
import { useContextSchemas } from '@/rule-sets/queries';
import { useMe } from '@/shell/me';
import { strings } from '@/strings';
import { ArchiveConditionButton } from './ArchiveConditionButton';
import { ConditionEditorDialog } from './ConditionEditorDialog';
import { useConditions } from './queries';

const text = strings.conditions;

/** The library of conditions. `/conditions/:id` opens the editor of one. */
export function ConditionsPage() {
    const { id } = useParams();
    const navigate = useNavigate();
    const { canEdit } = useMe();
    const conditions = useConditions();
    // Only for the names: without them the ids are shown.
    const schemas = useContextSchemas();
    const [creating, setCreating] = useState(false);
    return (
        <div className="space-y-6">
            <PageHeader title={strings.nav.conditions} subtitle={text.subtitle}>
                {canEdit && (
                    <Button
                        onClick={() => {
                            setCreating(true);
                        }}
                    >
                        {text.create}
                    </Button>
                )}
            </PageHeader>
            {conditions.error && (
                <ProblemAlert
                    title={text.loadFailed}
                    error={conditions.error}
                    onRetry={() => void conditions.refetch()}
                />
            )}
            {conditions.isPending && <Loading />}
            {conditions.data?.length === 0 && (
                <p className="text-sm text-muted-foreground">{text.empty}</p>
            )}
            {conditions.data && conditions.data.length > 0 && (
                <div className="overflow-hidden rounded-lg border bg-background shadow-xs">
                    <Table aria-label={strings.nav.conditions}>
                        <TableHeader className="bg-muted/50">
                            <TableRow>
                                <TableHead className="px-4">{text.columns.name}</TableHead>
                                <TableHead className="px-4">{text.columns.contextSchema}</TableHead>
                                <TableHead className="px-4">{text.columns.latestVersion}</TableHead>
                                <TableHead className="px-4">{text.columns.usedBy}</TableHead>
                                <TableHead className="px-4">{text.columns.actions}</TableHead>
                            </TableRow>
                        </TableHeader>
                        <TableBody>
                            {conditions.data.map((condition) => (
                                <TableRow key={condition.id}>
                                    <th scope="row" className="px-4 py-3 text-left font-normal">
                                        <div className="font-medium">{condition.name}</div>
                                        <div className="font-mono text-xs text-muted-foreground">
                                            {condition.id}
                                        </div>
                                    </th>
                                    <TableCell className="px-4 py-3">
                                        {schemas.data?.find(
                                            (schema) => schema.id === condition.contextSchema,
                                        )?.name ?? condition.contextSchema}
                                    </TableCell>
                                    <TableCell className="px-4 py-3">
                                        {strings.ruleSets.version(condition.latestVersion)}
                                    </TableCell>
                                    <TableCell className="px-4 py-3">
                                        {strings.ruleSets.count(condition.usedBy)}
                                    </TableCell>
                                    <TableCell className="px-4 py-3">
                                        <div className="flex items-center gap-2">
                                            <Button asChild variant="outline" size="sm">
                                                <Link
                                                    to={`/conditions/${condition.id}`}
                                                    aria-label={(canEdit
                                                        ? text.editLabel
                                                        : text.viewLabel)(condition.name)}
                                                >
                                                    {canEdit ? text.edit : text.view}
                                                </Link>
                                            </Button>
                                            {canEdit && condition.usedBy === 0 && (
                                                <ArchiveConditionButton condition={condition} />
                                            )}
                                        </div>
                                    </TableCell>
                                </TableRow>
                            ))}
                        </TableBody>
                    </Table>
                </div>
            )}
            {creating && (
                <ConditionEditorDialog
                    mode="create"
                    onClose={() => {
                        setCreating(false);
                    }}
                />
            )}
            {id !== undefined && (
                <ConditionEditorDialog
                    key={id}
                    mode="edit"
                    conditionId={id}
                    onClose={() => void navigate('/conditions')}
                />
            )}
        </div>
    );
}
