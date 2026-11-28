import type { RouteObject } from 'react-router';
import { NotFoundPage } from '@/pages/NotFoundPage';
import { PlaceholderPage } from '@/pages/PlaceholderPage';
import { RuleSetPlaceholderPage } from '@/pages/RuleSetPlaceholderPage';
import { RuleSetListPage } from '@/rule-sets/RuleSetListPage';
import { Layout } from '@/shell/Layout';
import { strings } from '@/strings';

export const routes: RouteObject[] = [
    {
        element: <Layout />,
        children: [
            { path: '/', element: <RuleSetListPage /> },
            {
                path: '/rule-sets/:id',
                element: <RuleSetPlaceholderPage title={strings.pages.editor} />,
            },
            {
                path: '/rule-sets/:id/history',
                element: <RuleSetPlaceholderPage title={strings.pages.history} />,
            },
            {
                path: '/rule-sets/:id/versions/:version',
                element: <RuleSetPlaceholderPage title={strings.pages.version} />,
            },
            { path: '/conditions', element: <PlaceholderPage title={strings.nav.conditions} /> },
            { path: '/code-rules', element: <PlaceholderPage title={strings.nav.codeRules} /> },
            { path: '/audit', element: <PlaceholderPage title={strings.nav.audit} /> },
            { path: '*', element: <NotFoundPage /> },
        ],
    },
];
