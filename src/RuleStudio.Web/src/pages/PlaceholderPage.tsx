import { PageHeader } from '@/components/PageHeader';
import { strings } from '@/strings';

/** Where a later task puts its page. */
export function PlaceholderPage({ title, subtitle }: { title: string; subtitle?: string }) {
    return (
        <div className="space-y-6">
            <PageHeader title={title} subtitle={subtitle} />
            <p className="rounded-lg border border-dashed bg-background px-6 py-12 text-center text-sm text-muted-foreground">
                {strings.pages.notBuilt}
            </p>
        </div>
    );
}
