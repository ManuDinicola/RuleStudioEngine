import { Link } from 'react-router';
import { PageHeader } from '@/components/PageHeader';
import { strings } from '@/strings';

export function NotFoundPage() {
    return (
        <div className="space-y-4">
            <PageHeader title={strings.pages.notFound} subtitle={strings.pages.notFoundText} />
            <Link to="/" className="text-sm font-medium underline underline-offset-4">
                {strings.pages.backToRuleSets}
            </Link>
        </div>
    );
}
