import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { toFormula } from '@/canvas/formula';
import { useCatalog } from '@/catalog/queries';
import { Field } from '@/components/Field';
import { Loading } from '@/components/Loading';
import { ProblemAlert } from '@/components/ProblemAlert';
import {
    Dialog,
    DialogContent,
    DialogDescription,
    DialogHeader,
    DialogTitle,
} from '@/components/ui/dialog';
import { NativeSelect } from '@/components/ui/native-select';
import { strings } from '@/strings';
import { draftQuery, versionQuery } from './queries';
import { wordDiff, type DiffPart } from './word-diff';

const text = strings.compare;

type Target = 'active' | 'draft';

/** The formula of a version against the one of the active version or the draft. Mounted while it is open. */
export function CompareDialog({
    ruleSetId,
    version,
    activeVersion,
    hasDraft,
    onClose,
}: {
    ruleSetId: string;
    version: number;
    activeVersion: number | null;
    hasDraft: boolean;
    onClose: () => void;
}) {
    const active = activeVersion === version ? null : activeVersion;
    const [chosen, setChosen] = useState<Target>(active === null ? 'draft' : 'active');
    const possible = active !== null || hasDraft;

    return (
        <Dialog
            open
            onOpenChange={(open) => {
                if (!open) {
                    onClose();
                }
            }}
        >
            <DialogContent className="max-h-[calc(100vh-2rem)] overflow-y-auto sm:max-w-2xl">
                <DialogHeader>
                    <DialogTitle>{text.title(version)}</DialogTitle>
                    <DialogDescription>{text.description}</DialogDescription>
                </DialogHeader>
                {possible ? (
                    <>
                        <Field label={text.with}>
                            {(control) => (
                                <NativeSelect
                                    {...control}
                                    value={chosen}
                                    onChange={(event) => {
                                        setChosen(event.target.value as Target);
                                    }}
                                >
                                    {active !== null && (
                                        <option value="active">{text.active(active)}</option>
                                    )}
                                    {hasDraft && <option value="draft">{text.draft}</option>}
                                </NativeSelect>
                            )}
                        </Field>
                        <Comparison
                            ruleSetId={ruleSetId}
                            version={version}
                            other={chosen === 'active' ? active : null}
                        />
                    </>
                ) : (
                    <p className="text-sm">{text.nothing}</p>
                )}
            </DialogContent>
        </Dialog>
    );
}

function Comparison({
    ruleSetId,
    version,
    other,
}: {
    ruleSetId: string;
    version: number;
    /** The version to compare with; null for the draft. */
    other: number | null;
}) {
    const mine = useQuery(versionQuery(ruleSetId, version));
    const theirVersion = useQuery({
        ...versionQuery(ruleSetId, other ?? 0),
        enabled: other !== null,
    });
    const draft = useQuery({ ...draftQuery(ruleSetId), enabled: other === null });
    const theirs = other === null ? draft : theirVersion;
    const before = mine.data?.graph;
    const after = theirs.data?.graph;
    // One catalog for both, so that both are written the same way.
    const { catalog, error: catalogError } = useCatalog(
        before && after ? { ...before, nodes: [...before.nodes, ...after.nodes] } : undefined,
    );
    const error = mine.error ?? theirs.error;

    if (error) {
        return <ProblemAlert title={text.failed} error={error} />;
    }
    if (!before || !after) {
        return <Loading />;
    }
    const parts = wordDiff(toFormula(before, catalog), toFormula(after, catalog));
    return (
        <>
            {catalogError && (
                <ProblemAlert title={strings.ruleSet.catalogFailed} error={catalogError} />
            )}
            {parts.every((part) => part.kind === 'same') && (
                <p role="status" className="text-sm font-medium">
                    {text.same}
                </p>
            )}
            <p data-diff className="rounded-md border p-3 font-mono text-sm leading-7 break-words">
                {parts.map((part, index) => (
                    <Part key={index} part={part} />
                ))}
            </p>
        </>
    );
}

function Part({ part }: { part: DiffPart }) {
    if (part.kind === 'removed') {
        return (
            <del className="rounded-sm bg-red-100 text-red-900" title={text.removed}>
                {part.text}
            </del>
        );
    }
    if (part.kind === 'added') {
        return (
            <ins className="rounded-sm bg-green-100 text-green-900" title={text.added}>
                {part.text}
            </ins>
        );
    }
    return <span>{part.text}</span>;
}
