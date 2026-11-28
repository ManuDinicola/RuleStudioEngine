import { LockIcon, PlusIcon, SearchIcon, TriangleAlertIcon } from 'lucide-react';
import { useId, useState } from 'react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { cn } from '@/lib/utils';
import { strings } from '@/strings';
import { dragType, searchItems, type PaletteGroup, type PaletteItem } from './palette-items';

const text = strings.editor.palette;

const card = 'rounded-md border-l-4';

const groups: { id: PaletteGroup; title: string; empty: string; style: string }[] = [
    {
        id: 'gates',
        title: text.gates,
        empty: text.noMatch,
        style: 'justify-center rounded-full border-slate-800 bg-slate-700 font-bold text-white hover:bg-slate-600',
    },
    {
        id: 'conditions',
        title: text.conditions,
        empty: text.noConditions,
        style: `${card} border-sky-300 border-l-sky-600 bg-sky-50 hover:bg-sky-100`,
    },
    {
        id: 'codeRules',
        title: text.codeRules,
        empty: text.noCodeRules,
        style: `${card} border-violet-300 border-l-violet-600 bg-violet-50 hover:bg-violet-100`,
    },
];

/** What can be put on the canvas. An item is dragged there, or added with Enter or a click. */
export function Palette({
    items,
    onAdd,
    onCreateCondition,
}: {
    items: PaletteItem[];
    onAdd: (item: PaletteItem) => void;
    onCreateCondition: () => void;
}) {
    const [search, setSearch] = useState('');
    const id = useId();
    const found = searchItems(items, search);
    const searching = search.trim() !== '';

    return (
        <aside
            aria-label={text.title}
            className="flex max-h-72 shrink-0 flex-col border-b md:max-h-none md:w-60 md:border-r md:border-b-0"
        >
            <div className="space-y-2 border-b p-3">
                <div className="relative">
                    <SearchIcon
                        aria-hidden="true"
                        className="pointer-events-none absolute top-2.5 left-2.5 size-4 text-muted-foreground"
                    />
                    <Input
                        type="search"
                        aria-label={text.search}
                        placeholder={text.search}
                        className="pl-8"
                        value={search}
                        onChange={(event) => {
                            setSearch(event.target.value);
                        }}
                    />
                </div>
                <p className="text-xs text-muted-foreground">{text.hint}</p>
            </div>
            <div className="min-h-0 flex-1 space-y-4 overflow-y-auto p-3">
                {groups.map((group) => {
                    const members = found.filter((item) => item.group === group.id);
                    if (searching && members.length === 0) {
                        return null;
                    }
                    return (
                        <section key={group.id} aria-labelledby={`${id}-${group.id}`}>
                            <div className="mb-1.5 flex items-center justify-between gap-2">
                                <h2
                                    id={`${id}-${group.id}`}
                                    className="text-xs font-semibold tracking-wide text-muted-foreground uppercase"
                                >
                                    {group.title}
                                </h2>
                                {group.id === 'conditions' && (
                                    <Button
                                        variant="outline"
                                        size="icon"
                                        className="size-6"
                                        aria-label={text.newCondition}
                                        title={text.newCondition}
                                        onClick={onCreateCondition}
                                    >
                                        <PlusIcon aria-hidden="true" />
                                    </Button>
                                )}
                            </div>
                            {members.length === 0 ? (
                                <p className="text-xs text-muted-foreground">{group.empty}</p>
                            ) : (
                                <ul
                                    className={cn(
                                        'grid gap-1.5',
                                        group.id === 'gates' && 'grid-cols-2',
                                    )}
                                >
                                    {members.map((item) => (
                                        <li key={item.key} className="min-w-0">
                                            <PaletteButton
                                                item={item}
                                                className={group.style}
                                                onAdd={onAdd}
                                            />
                                        </li>
                                    ))}
                                </ul>
                            )}
                        </section>
                    );
                })}
                {found.length === 0 && (
                    <p role="status" className="text-sm text-muted-foreground">
                        {text.noMatch}
                    </p>
                )}
            </div>
        </aside>
    );
}

function PaletteButton({
    item,
    className,
    onAdd,
}: {
    item: PaletteItem;
    className: string;
    onAdd: (item: PaletteItem) => void;
}) {
    const gate = item.group === 'gates';
    const name = gate ? text.gate(item.label) : item.label;
    const version = item.version === undefined ? undefined : strings.ruleSets.version(item.version);
    const locked = item.group === 'codeRules';
    // The label replaces the button's content, so what its icons say is given as its description.
    const notes = [
        item.deprecated && strings.codeRules.deprecated,
        locked && strings.codeRules.locked,
    ].filter(Boolean);
    const notesId = useId();
    const button = (
        <button
            type="button"
            draggable
            // The accessible name holds all the text the button shows, in its order (WCAG 2.5.3).
            aria-label={text.add(version === undefined ? name : `${name} ${version}`)}
            title={item.detail}
            aria-describedby={notes.length > 0 ? notesId : undefined}
            className={cn(
                'flex w-full cursor-grab items-center gap-1.5 border px-2.5 py-1.5 text-left text-sm transition-colors outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50 active:cursor-grabbing',
                className,
            )}
            onDragStart={(event) => {
                event.dataTransfer.setData(dragType, item.key);
                event.dataTransfer.effectAllowed = 'copy';
            }}
            onClick={() => {
                onAdd(item);
            }}
        >
            <span className={cn('truncate', !gate && 'flex-1 font-medium')}>{item.label}</span>
            {/* The space is for what reads the text: the gap seen between the two is the layout's. */}
            {version !== undefined && ' '}
            {version !== undefined && (
                <span className="text-xs text-muted-foreground">{version}</span>
            )}
            {item.deprecated && (
                <TriangleAlertIcon
                    role="img"
                    aria-label={strings.codeRules.deprecated}
                    className="size-3.5 shrink-0 text-amber-700"
                />
            )}
            {locked && (
                <LockIcon
                    role="img"
                    aria-label={strings.codeRules.locked}
                    className="size-3.5 shrink-0 text-muted-foreground"
                />
            )}
        </button>
    );
    return (
        <>
            {button}
            {notes.length > 0 && (
                <span id={notesId} hidden>
                    {[...notes, item.detail].filter(Boolean).join(' ')}
                </span>
            )}
        </>
    );
}
