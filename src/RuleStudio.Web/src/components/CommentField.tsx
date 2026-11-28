import { Field } from '@/components/Field';
import { Textarea } from '@/components/ui/textarea';
import { maxCommentLength } from './comment';

/** The comment that a publish or a retire needs. */
export function CommentField({
    label,
    hint,
    value,
    onChange,
}: {
    label: string;
    hint: string;
    value: string;
    onChange: (value: string) => void;
}) {
    return (
        <Field label={label} hint={hint}>
            {(control) => (
                <Textarea
                    {...control}
                    value={value}
                    maxLength={maxCommentLength}
                    onChange={(event) => {
                        onChange(event.target.value);
                    }}
                />
            )}
        </Field>
    );
}
