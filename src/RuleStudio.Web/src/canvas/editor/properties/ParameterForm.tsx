import { getDefaultRegistry } from '@rjsf/core';
import Form from '@rjsf/shadcn';
import type { RegistryWidgetsType, RJSFSchema, UiSchema } from '@rjsf/utils';
import { useState } from 'react';
import { sameValue } from '@/canvas/editor/same';
import { schemaValidator } from './schema-validator';
import { TagsField } from './TagsField';
import { ownStep, tagsUiSchema } from './ui-schema';

const fields = { tags: TagsField };
// The list of choices of the shadcn theme is a button without a name. The browser's own list has one.
const { SelectWidget } = getDefaultRegistry().widgets;
const widgets: RegistryWidgetsType = SelectWidget ? { SelectWidget } : {};

const selectClass =
    '[&_select]:h-9 [&_select]:w-full [&_select]:rounded-md [&_select]:border [&_select]:border-input [&_select]:bg-background [&_select]:px-3 [&_select]:text-sm [&_select[multiple]]:h-auto';

/** What the graph keeps of the form's data: no members without a value, and nothing at all rather than `{}`. */
function stored(data: unknown): unknown {
    const copy = JSON.parse(JSON.stringify(data ?? {})) as Record<string, unknown>;
    return Object.keys(copy).length > 0 ? copy : undefined;
}

/**
 * The parameters of a code rule as a form made from the rule's JSON schema. `onChange` gets the new parameters and, when
 * they come from typing in a field, the id of that field.
 */
export function ParameterForm({
    id,
    schema,
    parameters,
    onChange,
}: {
    /** Starts the ids of the fields. */
    id: string;
    schema: RJSFSchema;
    parameters: unknown;
    onChange: (parameters: unknown, field?: string) => void;
}) {
    const [form, setForm] = useState({
        data: parameters ?? {},
        stored: parameters,
        revision: 0,
    });
    // Parameters that did not come from this form, such as after undo, start a new form. A form that is handed other
    // data reports what it derives from it as a change, which would end up in the graph.
    if (!sameValue(form.stored, parameters)) {
        setForm({ data: parameters ?? {}, stored: parameters, revision: form.revision + 1 });
    }
    const uiSchema: UiSchema = tagsUiSchema(schema);

    return (
        <Form
            key={form.revision}
            idPrefix={id}
            schema={schema}
            uiSchema={uiSchema}
            formData={form.data}
            fields={fields}
            widgets={widgets}
            className={selectClass}
            validator={schemaValidator}
            liveValidate
            noHtml5Validate
            // The form shows what the graph holds; it does not fill in values of its own.
            experimental_defaultFormStateBehavior={{ emptyObjectFields: 'skipDefaults' }}
            showErrorList={false}
            onChange={(event, field) => {
                const next = stored(event.formData);
                setForm({ ...form, data: event.formData as object, stored: next });
                onChange(next, field === ownStep ? undefined : field);
            }}
        >
            {/* No submit button: every change goes into the graph at once. */}
            <></>
        </Form>
    );
}
