import { Editor } from '@monaco-editor/react';
import { useEffect, useId } from 'react';
import { Loading } from '@/components/Loading';
import type { JsonEditorProps } from './JsonEditor';
import { bindSchema } from './monaco';
import { useTextSync } from './useTextSync';

/** The editor itself, with a model of its own that the schema is bound to. */
export default function MonacoJsonEditor({ label, value, schema, onChange }: JsonEditorProps) {
    const path = `inmemory://studio/${useId().replace(/[^a-z0-9]/gi, '')}.json`;
    useEffect(() => bindSchema(path, schema), [path, schema]);
    const text = useTextSync(value, onChange);
    return (
        <Editor
            height="100%"
            language="json"
            path={path}
            // Not `value`: the library would put it back into the editor after more has been typed (see useTextSync).
            defaultValue={value}
            saveViewState={false}
            loading={<Loading />}
            onMount={text.onMount}
            onChange={text.onChange}
            options={{
                ariaLabel: label,
                automaticLayout: true,
                minimap: { enabled: false },
                scrollBeyondLastLine: false,
                // The suggestions and hovers are not cut off by the panel around the editor. In a dialog, which is
                // moved with a transform, fixed positions would be wrong.
                fixedOverflowWidgets: schema !== undefined,
                wordBasedSuggestions: 'off',
                links: false,
                tabSize: 2,
                fontSize: 12,
            }}
        />
    );
}
