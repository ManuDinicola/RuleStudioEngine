import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { strings } from '@/strings';
import { renderApp } from '@/test/app';
import { json, me } from '@/test/server';
import { editor, ruleSet, serveStudio } from '@/test/studio';

const text = strings.ruleSets;
const shipping = ruleSet('shipping', { name: 'Shipping costs', contextSchema: 'order' });
const two = [
    ruleSet('credit.limit', {
        name: 'Credit limit',
        activeVersion: 3,
        lastPublishedBy: 'pia',
        lastPublishedAt: '2026-11-27T09:05:00Z',
        hasDraft: true,
        draftUpdatedBy: 'eve',
        draftUpdatedAt: '2026-11-28T10:30:00Z',
    }),
    shipping,
];

function rowNames(): (string | null)[] {
    return screen
        .getAllByRole('rowheader')
        .map((cell) => within(cell).getByRole('link').textContent);
}

describe('the rule-set list', () => {
    it('shows the state of each rule set', async () => {
        serveStudio({ ruleSets: two });

        renderApp();

        const link = await screen.findByRole('link', { name: 'Credit limit' });
        const tableRow = link.closest('tr') as HTMLElement;
        const row = within(tableRow);
        expect(await row.findByText('Person')).toBeInTheDocument();
        expect(row.getByText('credit.limit')).toBeInTheDocument();
        expect(row.getByText(text.version(3))).toBeInTheDocument();
        expect(row.getByText(text.editedBy('eve'))).toBeInTheDocument();
        expect(row.getByText('pia')).toBeInTheDocument();
        expect(tableRow).toHaveTextContent('2026');
        const other = screen.getByRole('link', { name: 'Shipping costs' });
        expect(other).toHaveAttribute('href', '/rule-sets/shipping');
        expect(other.closest('tr')).toHaveTextContent(text.noDraft);
        expect(other.closest('tr')).toHaveTextContent(text.notPublished);
    });

    it('offers a viewer no write controls', async () => {
        serveStudio({ user: me, ruleSets: two });

        renderApp();

        await screen.findByRole('link', { name: 'Shipping costs' });
        expect(screen.queryByRole('button', { name: text.create })).not.toBeInTheDocument();
        expect(screen.queryByRole('button', { name: /delete/i })).not.toBeInTheDocument();
        expect(screen.queryByRole('columnheader', { name: text.columns.actions })).toBeNull();
    });

    it('offers an editor to create, and to delete only what was never published', async () => {
        serveStudio({ user: editor, ruleSets: two });

        renderApp();

        await screen.findByRole('link', { name: 'Shipping costs' });
        expect(screen.getByRole('button', { name: text.create })).toBeInTheDocument();
        const deletes = screen.getAllByRole('button', { name: /delete/i });
        expect(deletes).toHaveLength(1);
        expect(deletes[0]).toHaveAccessibleName(text.deleteLabel('Shipping costs'));
    });

    it('filters by name or id and by context schema', async () => {
        const user = userEvent.setup();
        serveStudio({ ruleSets: two });
        renderApp();
        await screen.findByRole('option', { name: 'Person' });
        const search = screen.getByRole('searchbox', { name: text.search });
        const schema = screen.getByRole('combobox', { name: text.schemaFilter });

        await user.type(search, 'LIMIT');
        expect(rowNames()).toEqual(['Credit limit']);

        await user.clear(search);
        await user.type(search, 'shipping');
        expect(rowNames()).toEqual(['Shipping costs']);

        await user.clear(search);
        await user.selectOptions(schema, 'person');
        expect(rowNames()).toEqual(['Credit limit']);
        expect(screen.getByRole('status')).toHaveTextContent(text.countFiltered(1, 2));

        await user.type(search, 'ship');
        expect(screen.getByText(text.noMatch)).toBeInTheDocument();
        await user.click(screen.getByRole('button', { name: text.clearFilters }));
        expect(rowNames()).toEqual(['Credit limit', 'Shipping costs']);
    });

    it('says when there are none', async () => {
        serveStudio();

        renderApp();

        expect(await screen.findByText(text.empty)).toBeInTheDocument();
    });

    it('shows why the list could not be read and tries again', async () => {
        const user = userEvent.setup();
        let fail = true;
        serveStudio({
            ruleSets: two,
            handle: (_, path) =>
                fail && path === '/api/v1/rule-sets'
                    ? json(500, { type: 'internal-error', title: 'Boom', detail: 'It broke.' })
                    : undefined,
        });
        renderApp();
        expect(await screen.findByRole('alert')).toHaveTextContent('It broke.');

        fail = false;
        await user.click(screen.getByRole('button', { name: strings.common.retry }));

        expect(await screen.findByRole('link', { name: 'Shipping costs' })).toBeInTheDocument();
    });
});

describe('a new rule set', () => {
    async function openDialog() {
        const user = userEvent.setup();
        await user.click(await screen.findByRole('button', { name: text.create }));
        const dialog = within(screen.getByRole('dialog', { name: text.newTitle }));
        await dialog.findByRole('option', { name: 'Order' });
        return { user, dialog };
    }

    async function fill({ user, dialog }: Awaited<ReturnType<typeof openDialog>>, id: string) {
        await user.type(dialog.getByLabelText(text.fields.id), id);
        await user.type(dialog.getByLabelText(text.fields.name), '  New set  ');
        await user.selectOptions(dialog.getByLabelText(text.fields.contextSchema), 'order');
        await user.click(dialog.getByRole('button', { name: text.submit }));
    }

    it('is created by the API and then opened', async () => {
        const requests = serveStudio({
            user: editor,
            handle: (request, path) =>
                request.method === 'POST' && path === '/api/v1/rule-sets'
                    ? json(201, { ...ruleSet('new-set'), versions: [] })
                    : undefined,
        });
        const { router } = renderApp();

        await fill(await openDialog(), 'new-set');

        await waitFor(() => {
            expect(router.state.location.pathname).toBe('/rule-sets/new-set');
        });
        const post = requests.find((request) => request.method === 'POST');
        expect(post?.headers.get('X-XSRF-TOKEN')).toBe('token-1');
        expect(await post?.json()).toEqual({
            id: 'new-set',
            name: 'New set',
            description: null,
            contextSchema: 'order',
        });
    });

    it.each(['Capital', 'a..b', '-a', 'a_b', 'a b'])(
        'refuses the id "%s" without calling the API',
        async (id) => {
            const requests = serveStudio({ user: editor });
            renderApp();
            const { user, dialog } = await openDialog();

            await user.type(dialog.getByLabelText(text.fields.id), id);
            await user.click(dialog.getByRole('button', { name: text.submit }));

            const field = dialog.getByLabelText(text.fields.id);
            expect(field).toHaveAttribute('aria-invalid', 'true');
            expect(field).toHaveAccessibleDescription(new RegExp(text.errors.slug));
            expect(field).toHaveFocus();
            expect(dialog.getByLabelText(text.fields.name)).toHaveAccessibleDescription(
                text.errors.required,
            );
            expect(requests.every((request) => request.method === 'GET')).toBe(true);
        },
    );

    it('stays open and says why the API refused it', async () => {
        serveStudio({
            user: editor,
            handle: (request) =>
                request.method === 'POST'
                    ? json(409, { type: 'conflict', title: 'Conflict', detail: 'Id is taken.' })
                    : undefined,
        });
        const { router } = renderApp();
        const opened = await openDialog();

        await fill(opened, 'taken');

        expect(await opened.dialog.findByRole('alert')).toHaveTextContent('Id is taken.');
        expect(router.state.location.pathname).toBe('/');
    });

    it('says when the context schemas cannot be read', async () => {
        const user = userEvent.setup();
        serveStudio({
            user: editor,
            handle: (_, path) =>
                path === '/api/v1/catalog/context-schemas'
                    ? json(502, {
                          type: 'engine-unavailable',
                          title: 'Bad Gateway',
                          detail: 'The engine does not answer.',
                      })
                    : undefined,
        });
        renderApp();

        await user.click(await screen.findByRole('button', { name: text.create }));

        const dialog = within(screen.getByRole('dialog'));
        expect(await dialog.findByRole('alert')).toHaveTextContent('The engine does not answer.');
    });
});

describe('deleting a rule set', () => {
    const deleteButton = () =>
        screen.findByRole('button', { name: text.deleteLabel('Shipping costs') });

    it('asks first, then calls the API and reads the list again', async () => {
        const user = userEvent.setup();
        let deleted = false;
        const requests = serveStudio({
            user: editor,
            handle: (request, path) => {
                if (request.method === 'DELETE') {
                    deleted = true;
                    return new Response(null, { status: 204 });
                }
                return path === '/api/v1/rule-sets'
                    ? json(200, deleted ? [] : [shipping])
                    : undefined;
            },
        });
        renderApp();

        await user.click(await deleteButton());
        await user.click(screen.getByRole('button', { name: strings.common.cancel }));
        expect(requests.some((request) => request.method === 'DELETE')).toBe(false);

        await user.click(await deleteButton());
        const dialog = within(screen.getByRole('dialog', { name: text.deleteTitle }));
        await user.click(dialog.getByRole('button', { name: text.delete }));

        expect(await screen.findByText(text.empty)).toBeInTheDocument();
        expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        const call = requests.find((request) => request.method === 'DELETE');
        expect(new URL(call?.url ?? '').pathname).toBe('/api/v1/rule-sets/shipping');
    });

    it('says why it could not be deleted', async () => {
        const user = userEvent.setup();
        serveStudio({
            user: editor,
            ruleSets: two,
            handle: (request) =>
                request.method === 'DELETE'
                    ? json(409, { type: 'conflict', title: 'Conflict', detail: 'It has versions.' })
                    : undefined,
        });
        renderApp();

        await user.click(await deleteButton());
        const dialog = within(screen.getByRole('dialog'));
        await user.click(dialog.getByRole('button', { name: text.delete }));

        expect(await dialog.findByRole('alert')).toHaveTextContent('It has versions.');
    });
});
