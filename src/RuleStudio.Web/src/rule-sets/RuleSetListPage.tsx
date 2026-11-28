import { SearchIcon } from 'lucide-react';
import { useState, type ReactNode } from 'react';
import { PageHeader } from '@/components/PageHeader';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { NativeSelect } from '@/components/ui/native-select';
import { useMe } from '@/shell/me';
import { strings } from '@/strings';
import { filterRuleSets } from './filter';
import { ImportRuleSetDialog } from './ImportRuleSetDialog';
import { NewRuleSetDialog } from './NewRuleSetDialog';
import { useContextSchemas, useRuleSets, type RuleSetListItem } from './queries';
import { RuleSetTable } from './RuleSetTable';

const text = strings.ruleSets;

export function RuleSetListPage() {
    const { canEdit, canPublish } = useMe();
    const ruleSets = useRuleSets();
    return (
        <div className="space-y-6">
            <PageHeader title={text.title} subtitle={text.subtitle}>
                {canEdit && (
                    <>
                        <ImportRuleSetDialog />
                        <NewRuleSetDialog />
                    </>
                )}
            </PageHeader>
            {ruleSets.error && (
                <ProblemAlert
                    title={text.loadFailed}
                    error={ruleSets.error}
                    onRetry={() => void ruleSets.refetch()}
                />
            )}
            {ruleSets.data ? (
                <RuleSetList ruleSets={ruleSets.data} canEdit={canEdit} canPublish={canPublish} />
            ) : (
                ruleSets.isPending && (
                    <p role="status" className="text-sm text-muted-foreground">
                        {strings.app.loading}
                    </p>
                )
            )}
        </div>
    );
}

function RuleSetList({
    ruleSets,
    canEdit,
    canPublish,
}: {
    ruleSets: RuleSetListItem[];
    canEdit: boolean;
    canPublish: boolean;
}) {
    const [search, setSearch] = useState('');
    const [schema, setSchema] = useState('');
    // Only for the names: without the engine the ids are shown.
    const schemas = useContextSchemas();
    const schemaName = (id: string) => schemas.data?.find((known) => known.id === id)?.name ?? id;

    if (ruleSets.length === 0) {
        return <Empty message={text.empty} />;
    }

    const used = [...new Set(ruleSets.map((ruleSet) => ruleSet.contextSchema))].sort();
    // A chosen schema can vanish with the last rule set that used it.
    const chosen = used.includes(schema) ? schema : '';
    const shown = filterRuleSets(ruleSets, search, chosen);
    return (
        <div className="space-y-3">
            <div className="flex flex-wrap items-center gap-3">
                <div className="relative w-full sm:w-80">
                    <SearchIcon
                        aria-hidden="true"
                        className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted-foreground"
                    />
                    <Input
                        type="search"
                        aria-label={text.search}
                        placeholder={text.searchPlaceholder}
                        className="bg-background pl-9"
                        value={search}
                        onChange={(event) => {
                            setSearch(event.target.value);
                        }}
                    />
                </div>
                <NativeSelect
                    className="w-full sm:w-64"
                    aria-label={text.schemaFilter}
                    value={chosen}
                    onChange={(event) => {
                        setSchema(event.target.value);
                    }}
                >
                    <option value="">{text.allSchemas}</option>
                    {used.map((id) => (
                        <option key={id} value={id}>
                            {schemaName(id)}
                        </option>
                    ))}
                </NativeSelect>
                <p role="status" className="ml-auto text-sm text-muted-foreground">
                    {shown.length === ruleSets.length
                        ? text.count(ruleSets.length)
                        : text.countFiltered(shown.length, ruleSets.length)}
                </p>
            </div>
            {shown.length > 0 ? (
                <RuleSetTable
                    ruleSets={shown}
                    schemaName={schemaName}
                    canEdit={canEdit}
                    canPublish={canPublish}
                />
            ) : (
                <Empty message={text.noMatch}>
                    <Button
                        variant="outline"
                        size="sm"
                        onClick={() => {
                            setSearch('');
                            setSchema('');
                        }}
                    >
                        {text.clearFilters}
                    </Button>
                </Empty>
            )}
        </div>
    );
}

function Empty({ message, children }: { message: string; children?: ReactNode }) {
    return (
        <div className="flex flex-col items-center gap-3 rounded-lg border border-dashed bg-background px-6 py-12">
            <p className="text-sm text-muted-foreground">{message}</p>
            {children}
        </div>
    );
}
