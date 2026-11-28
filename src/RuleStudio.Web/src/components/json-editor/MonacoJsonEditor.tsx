import { Editor } from '@monaco-editor/react';
import { useEffect, useId } from 'react';
import { Loading } from '@/components/Loading';
import type { JsonEditorProps } from './JsonEditor';
import { bindSchema } from './monaco';

/** The editor itself, with a model of its own that the schema is bound to. */
export default function MonacoJsonEditor({ label, value, schema, onChange }: JsonEditorProps) {
    const path = `inmemory://studio/${useId().replace(/[^a-z0-9]/gi, '')}.json`;
    useEffect(() => bindSchema(path, schema), [path, schema]);
    return (
        <Editor
            height="100%"
            language="json"
            path={path}
            value={value}
            saveViewState={false}
            loading={<Loading />}
            onChange={(next) => {
                onChange(next ?? '');
            }}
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
