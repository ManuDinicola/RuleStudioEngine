import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it } from 'vitest';
import { renderApp } from '@/test/app';
import { stubCanvas } from '@/test/canvas';
import { loanSchema } from '@/test/conditions';
import { serveEditor } from '@/test/editor';
import { adult, condition, graph } from '@/test/graph';
import { json } from '@/test/server';
import { editor } from '@/test/studio';

const path = '/api/v1/conditions/applicant.is-adult';
const clauses = (age: number) => [{ field: 'applicant.age', operator: 'gte', value: age }];

/** The condition `applicant.is-adult` with versions 2 to `latest`; version n asks for the age 16 + n. */
function detail(latest: number) {
    return {
        id: adult.id,
        name: adult.name,
        description: null,
        contextSchema: 'loan-application',
        latestVersion: latest,
        match: 'all',
        clauses: clauses(16 + latest),
        usedBy: 0,
        archived: false,
        versions: Array.from({ length: latest - 1 }, (_, index) => ({
            version: index + 2,
            match: 'all',
            clauses: clauses(18 + index),
            comment: null,
            createdBy: 'eve',
            createdAt: '2026-01-01T00:00:00Z',
        })),
    };
}

/** Two nodes pin version 2 of the condition, whose newest version is `latest`. */
async function open(latest = 3) {
    let newest = latest;
    const requests = serveEditor(
        editor,
        false,
        graph([condition('a', adult.id, 2), condition('b', adult.id, 2)]),
        (request, requested) => {
            if (request.method === 'POST' && requested === `${path}/versions`) {
                newest += 1;
                return json(201, detail(newest));
            }
            switch (requested) {
                case '/api/v1/conditions':
                    return json(200, [detail(newest)]);
                case path:
                    return json(200, detail(newest));
                case `${path}/usages`:
                    return json(200, []);
                case '/api/v1/catalog/context-schemas':
                    return json(200, [
                        { id: 'loan-application', name: 'Loan', jsonSchema: loanSchema },
                    ]);
                default:
                    return undefined;
            }
        },
    );
    renderApp('/rule-sets/loan');
    const palette = await screen.findByRole('complementary', { name: 'Palette' });
    await within(palette).findByRole('button', { name: /^Add Applicant is an adult v[0-9]+$/ });
    await waitFor(() => {
        expect(node('a')).toHaveTextContent('applicant.age >= 18');
    });
    return { requests, palette, user: userEvent.setup() };
}

function node(id: string): HTMLElement {
    const found = document.querySelector<HTMLElement>(`.react-flow__node[data-id="${id}"]`);
    if (!found) {
        throw new Error(`No node ${id}.`);
    }
    return found;
}

const panel = () => screen.getByRole('complementary', { name: 'Properties' });
const update = (id: string) => within(node(id)).queryByRole('button', { name: /^Update / });

async function select(user: ReturnType<typeof userEvent.setup>, id: string) {
    node(id).focus();
    await user.keyboard('{Enter}');
}

beforeEach(stubCanvas);

describe('conditions on the canvas', () => {
    it('shows no badge while the node has the newest version', async () => {
        await open(2);
        expect(node('a')).toHaveTextContent('Applicant is an adult');
        expect(node('a')).toHaveTextContent('v2');
        expect(node('a')).not.toHaveTextContent('available');
        expect(update('a')).not.toBeInTheDocument();
    });

    it('updates only the node whose Update is used, as one step to undo', async () => {
        const { user } = await open();
        await waitFor(() => {
            expect(node('a')).toHaveTextContent('v3 available');
        });
        expect(node('b')).toHaveTextContent('v3 available');

        await user.click(within(node('a')).getByRole('button', { name: /^Update .* to v3$/ }));

        expect(node('a')).toHaveTextContent('applicant.age >= 19');
        expect(node('a')).not.toHaveTextContent('available');
        expect(node('b')).toHaveTextContent('applicant.age >= 18');
        expect(node('b')).toHaveTextContent('v3 available');
        expect(screen.getByText('Unsaved changes')).toBeInTheDocument();

        await user.click(screen.getByRole('button', { name: 'Undo' }));
        expect(node('a')).toHaveTextContent('v3 available');
    });

    it('updates from the properties panel', async () => {
        const { user } = await open();
        await select(user, 'b');
        await user.click(await within(panel()).findByRole('button', { name: 'Update to v3' }));
        expect(node('b')).toHaveTextContent('applicant.age >= 19');
        expect(node('a')).toHaveTextContent('v3 available');
        expect(
            within(panel()).queryByRole('button', { name: 'Update to v3' }),
        ).not.toBeInTheDocument();
        expect(panel()).toHaveFocus();
    });

    it('moves only the edited node to the version the dialog saves', async () => {
        const { user, requests } = await open(2);
        await select(user, 'a');
        await user.click(within(panel()).getByRole('button', { name: 'Edit condition' }));
        const dialog = await screen.findByRole('dialog', { name: 'Edit condition' });
        await user.click(await within(dialog).findByRole('button', { name: 'Save new version' }));

        await waitFor(() => {
            expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        });
        expect(requests.filter((request) => request.url.endsWith('/versions'))).toHaveLength(1);
        expect(node('a')).toHaveTextContent('v3');
        expect(node('a')).toHaveTextContent('applicant.age >= 19');
        expect(node('a')).not.toHaveTextContent('available');
        expect(node('b')).toHaveTextContent('applicant.age >= 18');
        await waitFor(() => {
            expect(node('b')).toHaveTextContent('v3 available');
        });
        expect(screen.getByText('Unsaved changes')).toBeInTheDocument();
    });

    it('creates a condition of the rule set schema from the palette', async () => {
        const { user, palette } = await open();
        await user.click(within(palette).getByRole('button', { name: 'New condition' }));
        const dialog = await screen.findByRole('dialog', { name: 'New condition' });
        const schema = await within(dialog).findByLabelText('Context schema');
        expect(schema).toHaveValue('loan-application');
        expect(schema).toBeDisabled();
        await user.click(within(dialog).getByRole('button', { name: 'Cancel' }));
        expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        expect(screen.queryByText('Unsaved changes')).not.toBeInTheDocument();
    });
});
