import type { RouteObject } from 'react-router';
import { CodeRulesPage } from '@/catalog/CodeRulesPage';
import { NotFoundPage } from '@/pages/NotFoundPage';
import { PlaceholderPage } from '@/pages/PlaceholderPage';
import { RuleSetPlaceholderPage } from '@/pages/RuleSetPlaceholderPage';
import { HistoryPage } from '@/rule-sets/HistoryPage';
import { RuleSetPage } from '@/rule-sets/RuleSetPage';
import { RuleSetListPage } from '@/rule-sets/RuleSetListPage';
import { Layout } from '@/shell/Layout';
import { strings } from '@/strings';

export const routes: RouteObject[] = [
    {
        element: <Layout />,
        children: [
            { path: '/', element: <RuleSetListPage /> },
            { path: '/rule-sets/:id', element: <RuleSetPage /> },
            { path: '/rule-sets/:id/history', element: <HistoryPage /> },
            {
                path: '/rule-sets/:id/versions/:version',
                element: <RuleSetPlaceholderPage title={strings.pages.version} />,
            },
            { path: '/conditions', element: <PlaceholderPage title={strings.nav.conditions} /> },
            { path: '/code-rules', element: <CodeRulesPage /> },
            { path: '/audit', element: <PlaceholderPage title={strings.nav.audit} /> },
            { path: '*', element: <NotFoundPage /> },
        ],
    },
];
