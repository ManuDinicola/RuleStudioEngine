import { lazy, Suspense } from 'react';
import type { RouteObject } from 'react-router';
import { CodeRulesPage } from '@/catalog/CodeRulesPage';
import { Loading } from '@/components/Loading';
import { NotFoundPage } from '@/pages/NotFoundPage';
import { PlaceholderPage } from '@/pages/PlaceholderPage';
import { RuleSetPage } from '@/rule-sets/RuleSetPage';
import { RuleSetListPage } from '@/rule-sets/RuleSetListPage';
import { Layout } from '@/shell/Layout';
import { strings } from '@/strings';

const ConditionsPage = lazy(async () => ({
    default: (await import('@/conditions/ConditionsPage')).ConditionsPage,
}));
const conditions = (
    <Suspense fallback={<Loading />}>
        <ConditionsPage />
    </Suspense>
);

const HistoryPage = lazy(async () => ({
    default: (await import('@/rule-sets/HistoryPage')).HistoryPage,
}));
// With React Flow, which is loaded when a diagram is first shown.
const VersionPage = lazy(async () => ({
    default: (await import('@/rule-sets/VersionPage')).VersionPage,
}));

export const routes: RouteObject[] = [
    {
        element: <Layout />,
        children: [
            { path: '/', element: <RuleSetListPage /> },
            { path: '/rule-sets/:id', element: <RuleSetPage /> },
            {
                path: '/rule-sets/:id/history',
                element: (
                    <Suspense fallback={<Loading />}>
                        <HistoryPage />
                    </Suspense>
                ),
            },
            {
                path: '/rule-sets/:id/versions/:version',
                element: (
                    <Suspense fallback={<Loading />}>
                        <VersionPage />
                    </Suspense>
                ),
            },
            { path: '/conditions', element: conditions },
            { path: '/conditions/:id', element: conditions },
            { path: '/code-rules', element: <CodeRulesPage /> },
            { path: '/audit', element: <PlaceholderPage title={strings.nav.audit} /> },
            { path: '*', element: <NotFoundPage /> },
        ],
    },
];
