import type { FieldProps } from '@rjsf/utils';
import { XIcon } from 'lucide-react';
import { useRef, useState } from 'react';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { strings } from '@/strings';
import { ownStep } from './ui-schema';

const text = strings.parameters;

/** The form field for a list of texts: one tag for each, and a box that adds more. */
export function TagsField({
    name,
    schema,
    formData,
    fieldPathId,
    required,
    disabled,
    readonly,
    rawErrors,
    onChange,
}: FieldProps) {
    const tags = Array.isArray(formData) ? (formData as string[]) : [];
    const [typed, setTyped] = useState('');
    const box = useRef<HTMLInputElement>(null);
    const id = fieldPathId.$id;
    const label = schema.title ?? name;
    const locked = disabled === true || readonly === true;

    function change(next: string[]) {
        // rjsf puts this field's id on a change without one, which would make all tags one step to undo.
        onChange(next, fieldPathId.path, undefined, ownStep);
    }

    function add() {
        const tag = typed.trim();
        if (tag !== '') {
            change([...tags, tag]);
        }
        setTyped('');
    }

    return (
        <div className="space-y-1.5">
            <Label htmlFor={id}>
                {label}
                {required && <span aria-hidden="true">*</span>}
            </Label>
            {schema.description && (
                <p className="text-xs text-muted-foreground">{schema.description}</p>
            )}
            {tags.length > 0 && (
                <ul aria-label={text.values(label)} className="flex flex-wrap gap-1">
                    {tags.map((tag, index) => (
                        <li key={`${String(index)}:${tag}`}>
                            <Badge variant="secondary">
                                <span className="max-w-40 truncate">{tag}</span>
                                {!locked && (
                                    <button
                                        type="button"
                                        aria-label={text.remove(tag)}
                                        className="rounded-full outline-none focus-visible:ring-2 focus-visible:ring-ring"
                                        onClick={() => {
                                            box.current?.focus();
                                            change(tags.filter((_, other) => other !== index));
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
                    ref={box}
                    id={id}
                    value={typed}
                    disabled={locked}
                    placeholder={text.tagHint}
                    aria-invalid={Boolean(rawErrors?.length)}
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
                <Button type="button" variant="outline" disabled={locked} onClick={add}>
                    {text.add}
                </Button>
            </div>
        </div>
    );
}
