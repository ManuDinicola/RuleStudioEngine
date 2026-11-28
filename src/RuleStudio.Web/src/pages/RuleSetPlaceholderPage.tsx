import { useParams } from 'react-router';
import { strings } from '@/strings';
import { PlaceholderPage } from './PlaceholderPage';

export function RuleSetPlaceholderPage({ title }: { title: string }) {
    const { id = '', version } = useParams();
    return (
        <PlaceholderPage
            title={title}
            subtitle={
                version === undefined
                    ? strings.pages.ruleSet(id)
                    : strings.pages.ruleSetVersion(id, version)
            }
        />
    );
}
