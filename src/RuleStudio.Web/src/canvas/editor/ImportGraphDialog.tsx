import { useMutation } from '@tanstack/react-query';
import { useState } from 'react';
import type { Graph } from '@/canvas/types';
import { JsonEditor } from '@/components/json-editor/JsonEditor';
import { ProblemAlert } from '@/components/ProblemAlert';
import { Button } from '@/components/ui/button';
import {
    Dialog,
    DialogContent,
    DialogDescription,
    DialogFooter,
    DialogHeader,
    DialogTitle,
    DialogTrigger,
} from '@/components/ui/dialog';
import { strings } from '@/strings';
import { checkConditions } from './check-conditions';
import { readImport } from './graph-import';

const text = strings.json;

/** Asks for a graph or a SPEC 1 definition as JSON, and replaces the canvas with it. */
export function ImportGraphDialog({
    contextSchema,
    onImport,
}: {
    contextSchema: string;
    onImport: (graph: Graph) => void;
}) {
    const [open, setOpen] = useState(false);
    const [json, setJson] = useState('');
    const read = useMutation({
        mutationFn: async (value: string) => {
            const imported = readImport(value, contextSchema);
            await checkConditions(imported.conditions);
            return imported.graph;
        },
    });

    function change(next: boolean) {
        read.reset();
        setJson('');
        setOpen(next);
    }

    return (
        <Dialog open={open} onOpenChange={change}>
            <DialogTrigger asChild>
                <Button variant="outline" size="sm">
                    {text.import}
                </Button>
            </DialogTrigger>
            <DialogContent className="sm:max-w-2xl">
                <DialogHeader>
                    <DialogTitle>{text.importTitle}</DialogTitle>
                    <DialogDescription>{text.importDescription}</DialogDescription>
                </DialogHeader>
                <JsonEditor
                    className="h-64"
                    label={text.importField}
                    value={json}
                    onChange={setJson}
                />
                {read.error && <ProblemAlert title={text.importFailed} error={read.error} />}
                <DialogFooter>
                    <Button
                        variant="outline"
                        onClick={() => {
                            change(false);
                        }}
                    >
                        {strings.common.cancel}
                    </Button>
                    <Button
                        disabled={json.trim() === '' || read.isPending}
                        onClick={() => {
                            read.mutate(json, {
                                // Not called when the dialog was closed meanwhile.
                                onSuccess: (graph) => {
                                    onImport(graph);
                                    change(false);
                                },
                            });
                        }}
                    >
                        {read.isPending ? strings.common.working : text.replace}
                    </Button>
                </DialogFooter>
            </DialogContent>
        </Dialog>
    );
}
