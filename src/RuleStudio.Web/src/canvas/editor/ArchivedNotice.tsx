import { CircleAlertIcon, DownloadIcon } from 'lucide-react';
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { strings } from '@/strings';

const text = strings.saving;

/** Over an editor with unsaved changes whose rule set someone else archived: they can only be kept as a file. */
export function ArchivedNotice({ onExport }: { onExport: () => void }) {
    return (
        <Alert variant="destructive" className="bg-background">
            <CircleAlertIcon aria-hidden="true" />
            <AlertTitle className="line-clamp-none">{text.archivedTitle}</AlertTitle>
            <AlertDescription>
                <p>{text.archivedDescription}</p>
                <Button variant="outline" size="sm" className="mt-2" onClick={onExport}>
                    <DownloadIcon aria-hidden="true" />
                    {text.exportMine}
                </Button>
            </AlertDescription>
        </Alert>
    );
}
