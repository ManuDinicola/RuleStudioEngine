import { screen, within } from '@testing-library/react';
import { afterEach, describe, expect, it } from 'vitest';
import { strings } from '@/strings';
import { renderApp } from '@/test/app';
import { json } from '@/test/server';
import { editor, serveStudio } from '@/test/studio';

const unauthorized = () => json(401, { type: 'unauthorized', title: 'Unauthorized' });

describe('the shell', () => {
    afterEach(() => {
        window.history.replaceState(null, '', '/');
    });

    it('shows who is signed in with their role, the navigation and a skip link', async () => {
        serveStudio({ user: editor });

        renderApp();

        expect(await screen.findByText('eve')).toBeInTheDocument();
        expect(screen.getByText(strings.roles.editor)).toBeInTheDocument();
        const nav = screen.getByRole('navigation', { name: strings.nav.label });
        expect(
            within(nav)
                .getAllByRole('link')
                .map((link) => link.getAttribute('href')),
        ).toEqual(['/', '/conditions', '/code-rules', '/audit']);
        expect(within(nav).getByRole('link', { name: strings.nav.ruleSets })).toHaveAttribute(
            'aria-current',
            'page',
        );
        expect(screen.getByRole('link', { name: strings.nav.skip })).toHaveAttribute(
            'href',
            '#main',
        );
        expect(screen.getByRole('main')).toHaveAttribute('id', 'main');
    });

    it.each([
        ['/rule-sets/a.b', strings.pages.ruleSet('a.b')],
        ['/rule-sets/a.b/history', strings.pages.history],
        ['/rule-sets/a.b/versions/3', strings.pages.ruleSetVersion('a.b', '3')],
        ['/conditions', strings.nav.conditions],
        ['/code-rules', strings.nav.codeRules],
        ['/audit', strings.nav.audit],
        ['/nowhere', strings.pages.notFound],
    ])('has a page for %s', async (path, heading) => {
        serveStudio();

        renderApp(path);

        expect(await screen.findByRole('heading', { level: 1, name: heading })).toBeInTheDocument();
        expect(document.title).toBe(strings.app.documentTitle(heading));
    });

    it('sends someone who is not signed in to the sign-in, with the way back', async () => {
        serveStudio({ handle: unauthorized });
        window.history.replaceState(null, '', '/audit?user=ann');

        const { redirect } = renderApp('/audit');

        expect(await screen.findByRole('link', { name: strings.session.signIn })).toHaveAttribute(
            'href',
            '/auth/login?returnUrl=%2Faudit%3Fuser%3Dann',
        );
        expect(redirect).toHaveBeenCalledWith('/auth/login?returnUrl=%2Faudit%3Fuser%3Dann');
    });

    it('sends to the sign-in when a later call is refused', async () => {
        serveStudio({
            handle: (_, path) => (path === '/api/v1/rule-sets' ? unauthorized() : undefined),
        });

        const { redirect } = renderApp();

        await screen.findByText('ann');
        await expect.poll(() => redirect.mock.calls.length).toBeGreaterThan(0);
        expect(redirect).toHaveBeenCalledWith('/auth/login?returnUrl=%2F');
    });

    it('says why the user could not be read', async () => {
        serveStudio({
            handle: () =>
                json(403, { type: 'forbidden', title: 'Forbidden', detail: 'No Studio role.' }),
        });

        const { redirect } = renderApp();

        expect(await screen.findByRole('alert')).toHaveTextContent('No Studio role.');
        expect(redirect).not.toHaveBeenCalled();
    });
});
