import { ArrowDownIcon, ArrowUpIcon, GripVerticalIcon } from 'lucide-react';
import { useId, useLayoutEffect, useRef, useState } from 'react';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';

const text = strings.properties;

/** What a drag in this list carries: the id of the input's edge. */
const dragType = 'application/x-rule-studio-input';

export interface Input {
    edgeId: string;
    name: string;
}

/** The inputs of a gate in run order. The arrow buttons move one, and so does dragging it onto another. */
export function InputList({
    inputs,
    onMove,
}: {
    inputs: Input[];
    onMove: (edgeId: string, delta: number) => void;
}) {
    const heading = useId();
    const list = useRef<HTMLOListElement>(null);
    const refocus = useRef<string | null>(null);
    const [announcement, setAnnouncement] = useState('');

    // Moving a row in the document takes the focus from its button, so it is given back.
    useLayoutEffect(() => {
        if (refocus.current) {
            list.current?.querySelector<HTMLElement>(`[data-move="${refocus.current}"]`)?.focus();
            refocus.current = null;
        }
    });

    function move(from: number, to: number) {
        const input = inputs[from];
        if (input && inputs[to] && from !== to) {
            onMove(input.edgeId, to - from);
            setAnnouncement(text.moved(input.name, to + 1, inputs.length));
        }
    }

    return (
        <div className="space-y-1.5">
            <h4 id={heading} className="text-sm font-medium">
                {text.inputs}
            </h4>
            {inputs.length === 0 ? (
                <p className="text-sm text-muted-foreground">{text.noInputs}</p>
            ) : (
                <ol ref={list} aria-labelledby={heading} className="space-y-1">
                    {inputs.map(({ edgeId, name }, index) => (
                        <li
                            key={edgeId}
                            draggable
                            onDragStart={(event) => {
                                event.dataTransfer.setData(dragType, edgeId);
                            }}
                            onDragOver={(event) => {
                                if (event.dataTransfer.types.includes(dragType)) {
                                    event.preventDefault();
                                }
                            }}
                            onDrop={(event) => {
                                event.preventDefault();
                                const dragged = event.dataTransfer.getData(dragType);
                                move(
                                    inputs.findIndex((input) => input.edgeId === dragged),
                                    index,
                                );
                            }}
                            className="flex items-center gap-1 rounded-md border bg-background py-0.5 pr-0.5 pl-1 text-sm"
                        >
                            <GripVerticalIcon
                                aria-hidden="true"
                                className="size-4 shrink-0 cursor-grab text-muted-foreground"
                            />
                            <span className="w-4 shrink-0 text-xs text-muted-foreground">
                                {index + 1}
                            </span>
                            <span data-input-name className="min-w-0 flex-1 truncate" title={name}>
                                {name}
                            </span>
                            {(
                                [
                                    [-1, ArrowUpIcon, text.moveUp(name), index === 0],
                                    [
                                        1,
                                        ArrowDownIcon,
                                        text.moveDown(name),
                                        index === inputs.length - 1,
                                    ],
                                ] as const
                            ).map(([delta, Icon, label, atEnd]) => (
                                <Button
                                    key={delta}
                                    variant="ghost"
                                    size="icon-xs"
                                    data-move={`${edgeId}:${String(delta)}`}
                                    aria-label={label}
                                    // Not `disabled`: the button keeps the focus when its input reaches the end.
                                    aria-disabled={atEnd}
                                    className="aria-disabled:opacity-40"
                                    onClick={() => {
                                        refocus.current = `${edgeId}:${String(delta)}`;
                                        move(index, index + delta);
                                    }}
                                >
                                    <Icon aria-hidden="true" />
                                </Button>
                            ))}
                        </li>
                    ))}
                </ol>
            )}
            <p aria-live="polite" className="sr-only">
                {announcement}
            </p>
        </div>
    );
}
