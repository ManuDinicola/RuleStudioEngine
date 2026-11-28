import type { FieldProps } from '@rjsf/utils';
import { TagInput } from '@/components/TagInput';
import { Label } from '@/components/ui/label';
import { ownStep } from './ui-schema';

/** The form field for a list of texts. */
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
    const id = fieldPathId.$id;
    const label = schema.title ?? name;

    return (
        <div className="space-y-1.5">
            <Label htmlFor={id}>
                {label}
                {required && <span aria-hidden="true">*</span>}
            </Label>
            {schema.description && (
                <p className="text-xs text-muted-foreground">{schema.description}</p>
            )}
            <TagInput
                id={id}
                label={label}
                tags={tags}
                disabled={disabled === true || readonly === true}
                aria-invalid={Boolean(rawErrors?.length)}
                onChange={(next) => {
                    // rjsf puts this field's id on a change without one, which would make all tags one step to undo.
                    onChange(next, fieldPathId.path, undefined, ownStep);
                }}
            />
        </div>
    );
}
