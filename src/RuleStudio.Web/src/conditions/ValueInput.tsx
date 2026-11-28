import type { FieldControl } from '@/components/Field';
import { Input } from '@/components/ui/input';
import { NativeSelect } from '@/components/ui/native-select';
import { strings } from '@/strings';
import type { SchemaField } from './schema-fields';

const text = strings.conditions;

/** One value, typed as its field: an enum dropdown, a date picker, or a box. */
export function ScalarInput({
    field,
    value,
    placeholder,
    onChange,
    ...props
}: {
    field: SchemaField;
    value: string;
    placeholder?: string;
    onChange: (value: string) => void;
    id?: string;
    'aria-label'?: string;
    'aria-invalid'?: boolean;
    'aria-describedby'?: string;
}) {
    if (field.kind === 'enum') {
        // The engine takes an enum name in any case.
        const known = field.values.find((name) => name.toLowerCase() === value.toLowerCase());
        return (
            <NativeSelect
                {...props}
                value={known ?? value}
                onChange={(event) => {
                    onChange(event.target.value);
                }}
            >
                <option value="">{placeholder ?? text.chooseValue}</option>
                {field.values.map((name) => (
                    <option key={name} value={name}>
                        {name}
                    </option>
                ))}
            </NativeSelect>
        );
    }
    const numeric = field.kind === 'integer' || field.kind === 'number';
    return (
        <Input
            {...props}
            // A number box would drop what is not a number without a word, so it is a text box.
            type={field.kind === 'date' ? 'date' : 'text'}
            inputMode={numeric ? 'decimal' : undefined}
            autoComplete="off"
            spellCheck={false}
            placeholder={
                placeholder ?? (field.kind === 'date-time' ? text.dateTimeExample : undefined)
            }
            value={value}
            onChange={(event) => {
                onChange(event.target.value);
            }}
        />
    );
}

/** The values of `in` and `notIn` of an enum: one box for each name. */
export function EnumChoices({
    names,
    chosen,
    label,
    control,
    onChange,
}: {
    names: string[];
    chosen: string[];
    label: string;
    control: FieldControl;
    onChange: (chosen: string[]) => void;
}) {
    const has = (name: string) => chosen.some((one) => one.toLowerCase() === name.toLowerCase());
    return (
        <div
            role="group"
            aria-label={label}
            aria-describedby={control['aria-describedby']}
            id={control.id}
            className="flex flex-wrap gap-3"
        >
            {names.map((name) => (
                <label key={name} className="flex items-center gap-1.5 text-sm">
                    <input
                        type="checkbox"
                        className="size-4"
                        aria-invalid={control['aria-invalid']}
                        checked={has(name)}
                        onChange={(event) => {
                            onChange(
                                names.filter((other) =>
                                    other === name ? event.target.checked : has(other),
                                ),
                            );
                        }}
                    />
                    {name}
                </label>
            ))}
        </div>
    );
}
