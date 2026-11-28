/*
 * Monaco from this site only (SPEC 2 section 13, CSP `script-src 'self'`): the editor and the JSON language are
 * bundled, their workers are files of the build, and the loader of @monaco-editor/react is given the bundled instance,
 * so it never fetches Monaco from a CDN.
 */
import { loader } from '@monaco-editor/react';
// Every editor feature, before an editor exists: Monaco takes its services when it creates the first one.
import 'monaco-editor/features/register.all';
import * as monaco from 'monaco-editor/editor';
import EditorWorker from 'monaco-editor/editor/editor.worker?worker';
import JsonWorker from 'monaco-editor/languages/features/json/json.worker?worker';
import { jsonDefaults } from 'monaco-editor/languages/features/json/register';

self.MonacoEnvironment = {
    getWorker: (_, language) => (language === 'json' ? new JsonWorker() : new EditorWorker()),
};
loader.config({ monaco });

const schemas = new Map<string, unknown>();

// Monaco has one set of JSON settings for all its editors.
function configure() {
    jsonDefaults.setDiagnosticsOptions({
        validate: true,
        allowComments: false,
        trailingCommas: 'error',
        schemaValidation: 'error',
        // A `$schema` in the text is not fetched.
        enableSchemaRequest: false,
        schemas: [...schemas].map(([path, schema]) => ({
            uri: `${path}.schema`,
            fileMatch: [path],
            schema,
        })),
    });
}

configure();

/** Checks and completes the model at `path` against the schema, until the returned function is called. */
export function bindSchema(path: string, schema: unknown): () => void {
    if (schema !== undefined) {
        schemas.set(path, schema);
        configure();
    }
    return () => {
        if (schemas.delete(path)) {
            configure();
        }
    };
}
