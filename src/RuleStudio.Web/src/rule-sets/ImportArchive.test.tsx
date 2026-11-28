import { screen, waitFor, within } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderApp } from '@/test/app';
import { json, me } from '@/test/server';
import { editor, ruleSet, serveStudio } from '@/test/studio';

const publisher = { ...editor, canPublish: true };
const loan = ruleSet('loan', { name: 'Loan' });
const importPath = '/api/v1/rule-sets/import';

type Handle = NonNullable<Parameters<typeof serveStudio>[0]>['handle'];

async function open(user = publisher, handle?: Handle) {
    const requests = serveStudio({ user, ruleSets: [loan], handle });
    const { router } = renderApp('/');
    await screen.findByRole('table', { name: 'Rule sets' });
    return { requests, router, user: userEvent.setup() };
}

async function fill(user: UserEvent, definition: string) {
    await user.click(screen.getByRole('button', { name: 'Import' }));
    const dialog = await screen.findByRole('dialog', { name: 'Import a rule set' });
    await user.type(within(dialog).getByRole('textbox', { name: 'Id' }), 'copy');
    await user.type(within(dialog).getByRole('textbox', { name: 'Name' }), 'Copy');
    const field = await within(dialog).findByRole('textbox', { name: 'Definition (JSON)' });
    await user.click(field);
    await user.paste(definition);
    await user.click(within(dialog).getByRole('button', { name: 'Import' }));
    return dialog;
}

describe('importing a rule set', () => {
    it('is hidden from Viewers', async () => {
        await open(me);
        expect(screen.queryByRole('button', { name: 'Import' })).not.toBeInTheDocument();
    });

    it('sends the definition as typed and opens the new rule set', async () => {
        const definition = '{"contextSchema":"person","limit":1.00000000000000000001}';
        const { user, requests, router } = await open(publisher, (_, path) =>
            path === importPath ? json(201, { id: 'copy' }) : undefined,
        );
        await fill(user, definition);
        await waitFor(() => {
            expect(router.state.location.pathname).toBe('/rule-sets/copy');
        });
        const sent = requests.find((r) => new URL(r.url).pathname === importPath);
        expect(await sent?.clone().text()).toBe(
            `{"id":"copy","name":"Copy","description":null,"definition":${definition}}`,
        );
    });

    it('does not send what is not a JSON object', async () => {
        const { user, requests } = await open();
        const dialog = await fill(user, '[1]');
        expect(within(dialog).getByText('The definition must be a JSON object.')).toBeVisible();
        expect(requests.some((r) => r.method === 'POST')).toBe(false);
    });

    it('shows the problems of a refused definition', async () => {
        const { user } = await open(publisher, (_, path) =>
            path === importPath
                ? json(422, {
                      type: 'import-invalid',
                      title: 'Import invalid',
                      problems: [{ message: 'Unknown rule x.', code: 'rule-unknown' }],
                  })
                : undefined,
        );
        const dialog = await fill(user, '{}');
        expect(await within(dialog).findByText('Unknown rule x.')).toBeInTheDocument();
    });
});

describe('archiving a rule set', () => {
    it('is offered to Publishers only', async () => {
        await open(editor);
        expect(screen.queryByRole('button', { name: 'Archive Loan' })).not.toBeInTheDocument();
    });

    it('asks first, then archives', async () => {
        const path = '/api/v1/rule-sets/loan/archive';
        const { user, requests } = await open(publisher, (_, asked) =>
            asked === path ? new Response(null, { status: 204 }) : undefined,
        );
        await user.click(screen.getByRole('button', { name: 'Archive Loan' }));
        const dialog = await screen.findByRole('dialog', { name: 'Archive rule set?' });
        expect(requests.some((r) => r.method === 'POST')).toBe(false);
        await user.click(within(dialog).getByRole('button', { name: 'Archive' }));
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        });
        expect(requests.some((r) => new URL(r.url).pathname === path)).toBe(true);
    });
});
