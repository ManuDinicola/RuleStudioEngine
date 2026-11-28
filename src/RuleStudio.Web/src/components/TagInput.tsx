import { XIcon } from 'lucide-react';
import { useRef, useState } from 'react';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { strings } from '@/strings';

const text = strings.parameters;

/** A list of texts: one tag for each, and a box that adds more. */
export function TagInput({
    label,
    tags,
    disabled = false,
    onChange,
    ...control
}: {
    /** Names the list of tags. */
    label: string;
    tags: string[];
    disabled?: boolean;
    onChange: (tags: string[]) => void;
    id: string;
    'aria-invalid'?: boolean;
    'aria-describedby'?: string;
}) {
    const [typed, setTyped] = useState('');
    const box = useRef<HTMLInputElement>(null);

    function add() {
        const tag = typed.trim();
        if (tag !== '') {
            onChange([...tags, tag]);
        }
        setTyped('');
    }

    return (
        <div className="space-y-1.5">
            {tags.length > 0 && (
                <ul aria-label={text.values(label)} className="flex flex-wrap gap-1">
                    {tags.map((tag, index) => (
                        <li key={`${String(index)}:${tag}`}>
                            <Badge variant="secondary">
                                <span className="max-w-40 truncate">{tag}</span>
                                {!disabled && (
                                    <button
                                        type="button"
                                        aria-label={text.remove(tag)}
                                        className="rounded-full outline-none focus-visible:ring-2 focus-visible:ring-ring"
                                        onClick={() => {
                                            box.current?.focus();
                                            onChange(tags.filter((_, other) => other !== index));
                                        }}
                                    >
                                        <XIcon aria-hidden="true" className="size-3" />
                                    </button>
                                )}
                            </Badge>
                        </li>
                    ))}
                </ul>
            )}
            <div className="flex gap-1">
                <Input
                    {...control}
                    ref={box}
                    value={typed}
                    disabled={disabled}
                    placeholder={text.tagHint}
                    onChange={(event) => {
                        setTyped(event.target.value);
                    }}
                    onKeyDown={(event) => {
                        if (event.key === 'Enter') {
                            event.preventDefault();
                            add();
                        }
                    }}
                    // What was typed is not lost when the focus moves on.
                    onBlur={add}
                />
                <Button type="button" variant="outline" disabled={disabled} onClick={add}>
                    {text.add}
                </Button>
            </div>
        </div>
    );
}
