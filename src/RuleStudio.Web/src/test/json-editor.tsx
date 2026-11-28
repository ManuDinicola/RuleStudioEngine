import type { JsonEditorProps } from '@/components/json-editor/JsonEditor';

/** What stands in for Monaco in unit tests, which cannot run it: a text box that shows which schema it got. */
export default function FakeJsonEditor({ label, value, schema, onChange }: JsonEditorProps) {
    return (
        <textarea
            aria-label={label}
            data-schema={JSON.stringify(schema)}
            value={value}
            onChange={(event) => {
                onChange(event.target.value);
            }}
        />
    );
}
