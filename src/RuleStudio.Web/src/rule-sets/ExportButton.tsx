import { useMutation } from '@tanstack/react-query';
import { DownloadIcon } from 'lucide-react';
import { api } from '@/api/client';
import { expectData } from '@/api/expect-data';
import { Button } from '@/components/ui/button';
import { downloadText } from '@/lib/download';
import { strings } from '@/strings';

const text = strings.lifecycle;

/** Downloads a version as a rule-set definition, exactly as the host writes it. */
export function ExportButton({
    ruleSetId,
    version,
    onError,
}: {
    ruleSetId: string;
    version: number;
    onError: (error: Error) => void;
}) {
    const download = useMutation({
        mutationFn: async () =>
            expectData<string>(
                await api.GET('/api/v1/rule-sets/{id}/export', {
                    params: { path: { id: ruleSetId }, query: { version } },
                    parseAs: 'text',
                }),
            ),
        onSuccess: (json) => {
            downloadText(`${ruleSetId}-v${String(version)}.json`, json);
        },
        onError,
    });
    return (
        <Button
            variant="ghost"
            size="sm"
            aria-label={text.exportLabel(version)}
            disabled={download.isPending}
            onClick={() => {
                download.mutate();
            }}
        >
            <DownloadIcon aria-hidden="true" />
            {text.export}
        </Button>
    );
}
