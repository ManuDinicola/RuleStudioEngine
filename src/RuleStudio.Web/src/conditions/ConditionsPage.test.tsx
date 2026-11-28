import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderApp } from '@/test/app';
import { loanSchema } from '@/test/conditions';
import { json } from '@/test/server';
import { editor, serveStudio } from '@/test/studio';

const adult = {
    id: 'applicant.is-adult',
    name: 'Applicant is an adult',
    description: null,
    contextSchema: 'loan',
    latestVersion: 2,
    match: 'all',
    clauses: [{ field: 'applicant.age', operator: 'gte', value: 18 }],
    usedBy: 2,
    archived: false,
};
const spare = { ...adult, id: 'spare', name: 'Spare', latestVersion: 1, usedBy: 0 };
const detail = {
    ...adult,
    versions: [
        {
            version: 2,
            match: 'all',
            clauses: adult.clauses,
            comment: null,
            createdBy: 'eve',
            createdAt: '2026-01-01T00:00:00Z',
        },
    ],
};

type Handler = (request: Request, path: string) => Response | undefined;

function serveLibrary(user = editor, own?: Handler) {
    return serveStudio({
        user,
        handle: (request, path) => {
            const answer = own?.(request, path);
            if (answer) {
                return answer;
            }
            if (request.method !== 'GET') {
                return undefined;
            }
            switch (path) {
                case '/api/v1/catalog/context-schemas':
                    return json(200, [{ id: 'loan', name: 'Loan', jsonSchema: loanSchema }]);
                case '/api/v1/conditions':
                    return json(200, [adult, spare]);
                case '/api/v1/conditions/applicant.is-adult':
                    return json(200, detail);
                case '/api/v1/conditions/applicant.is-adult/usages':
                    return json(200, [
                        {
                            ruleSetId: 'loan.eligibility',
                            ruleSetName: 'Loan eligibility',
                            version: 3,
                            conditionVersion: 1,
                            status: 'Published',
                        },
                    ]);
            }
            return undefined;
        },
    });
}

async function openNew() {
    const user = userEvent.setup();
    renderApp('/conditions');
    await user.click(await screen.findByRole('button', { name: 'New condition' }));
    const dialog = await screen.findByRole('dialog', { name: 'New condition' });
    const schema = await within(dialog).findByLabelText('Context schema');
    await user.selectOptions(schema, await within(dialog).findByRole('option', { name: 'Loan' }));
    return { user, dialog };
}

const posts = (requests: Request[]) => requests.filter((r) => r.method === 'POST');

describe('conditions library', () => {
    it('lists the conditions and offers archive only for an unused one', async () => {
        let archived = false;
        const requests = serveLibrary(editor, (_, path) => {
            if (path === '/api/v1/conditions/spare/archive') {
                archived = true;
                return new Response(null, { status: 204 });
            }
            return path === '/api/v1/conditions' && archived ? json(200, [adult]) : undefined;
        });
        const user = userEvent.setup();
        renderApp('/conditions');
        const row = await screen.findByRole('row', { name: /Applicant is an adult/ });
        expect(row).toHaveTextContent('applicant.is-adult');
        expect(row).toHaveTextContent('v2');
        expect(row).toHaveTextContent('2 rule sets');
        expect(within(row).queryByRole('button', { name: /Archive/ })).not.toBeInTheDocument();

        await user.click(screen.getByRole('button', { name: 'Archive Spare' }));
        const confirm = await screen.findByRole('dialog');
        await user.click(within(confirm).getByRole('button', { name: 'Archive' }));
        await waitFor(() => {
            expect(screen.queryByRole('row', { name: /Spare/ })).not.toBeInTheDocument();
        });
        expect(posts(requests)).toHaveLength(1);
    });

    it('lets a viewer only look at a condition and its usages', async () => {
        serveLibrary({ ...editor, canEdit: false });
        renderApp('/conditions/applicant.is-adult');
        const dialog = await screen.findByRole('dialog', { name: 'Condition' });
        const usages = await within(dialog).findByRole('table', { name: 'Usages' });
        expect(usages).toHaveTextContent('Loan eligibility');
        expect(usages).toHaveTextContent('v3');
        expect(await within(dialog).findByLabelText('Name')).toBeDisabled();
        expect(within(dialog).queryByRole('button', { name: /Save/ })).not.toBeInTheDocument();
        expect(screen.queryByText('New condition')).not.toBeInTheDocument();
    });
});

describe('condition editor', () => {
    it('keeps what was typed on Escape, and closes on Cancel', async () => {
        serveLibrary();
        const { user, dialog } = await openNew();
        await user.type(within(dialog).getByLabelText('Name'), 'Old enough');
        await user.keyboard('{Escape}');
        expect(screen.getByRole('dialog', { name: 'New condition' })).toBeInTheDocument();
        expect(within(dialog).getByLabelText('Name')).toHaveValue('Old enough');
        expect(within(dialog).getByText(/Cancel to discard/)).toBeInTheDocument();
        await user.click(within(dialog).getByRole('button', { name: 'Cancel' }));
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        });
    });

    it('offers only the number operators for applicant.age and previews the sentence', async () => {
        serveLibrary();
        const { user, dialog } = await openNew();
        await user.selectOptions(
            within(dialog).getByLabelText('Field of clause 1'),
            'applicant.age',
        );
        const operator = within(dialog).getByLabelText('Operator of clause 1');
        expect(
            within(operator)
                .getAllByRole<HTMLOptionElement>('option')
                .map((option) => option.value),
        ).toEqual(['eq', 'neq', 'lt', 'lte', 'gt', 'gte', 'between', 'in', 'notIn']);
        await user.selectOptions(operator, 'gte');
        await user.type(within(dialog).getByLabelText('Value of clause 1'), '18');
        expect(within(dialog).getByTestId('sentence')).toHaveTextContent('applicant.age >= 18');
    });

    it('rejects abc before saving, then saves the number', async () => {
        const requests = serveLibrary(editor, (request, path) =>
            request.method === 'POST' && path === '/api/v1/conditions'
                ? json(201, { ...detail, id: 'new-one', latestVersion: 1 })
                : undefined,
        );
        const { user, dialog } = await openNew();
        await user.type(within(dialog).getByLabelText('Id'), 'new-one');
        await user.type(within(dialog).getByLabelText('Name'), 'New one');
        await user.selectOptions(
            within(dialog).getByLabelText('Field of clause 1'),
            'applicant.age',
        );
        const value = within(dialog).getByLabelText('Value of clause 1');
        await user.type(value, 'abc');
        await user.click(within(dialog).getByRole('button', { name: 'Save' }));
        expect(value).toHaveAccessibleDescription(/Enter a number/);
        expect(value).toHaveAttribute('aria-invalid', 'true');
        expect(posts(requests)).toHaveLength(0);

        await user.clear(value);
        await user.type(value, '18');
        await user.click(within(dialog).getByRole('button', { name: 'Save' }));
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        });
        expect(await posts(requests)[0]?.clone().json()).toEqual({
            id: 'new-one',
            name: 'New one',
            description: null,
            contextSchema: 'loan',
            match: 'all',
            clauses: [{ field: 'applicant.age', operator: 'eq', value: 18 }],
        });
    });

    it('collects the values of in as tags', async () => {
        serveLibrary();
        const { user, dialog } = await openNew();
        await user.selectOptions(
            within(dialog).getByLabelText('Field of clause 1'),
            'applicant.age',
        );
        await user.selectOptions(within(dialog).getByLabelText('Operator of clause 1'), 'in');
        await user.type(within(dialog).getByLabelText('Value of clause 1'), '1{Enter}2{Enter}');
        expect(within(dialog).getByTestId('sentence')).toHaveTextContent('applicant.age in (1, 2)');
        await user.click(within(dialog).getByRole('button', { name: 'Remove 1' }));
        expect(within(dialog).getByTestId('sentence')).toHaveTextContent('applicant.age in (2)');
    });

    it('hints under a nullable field that other operators are false for no value', async () => {
        serveLibrary();
        const { user, dialog } = await openNew();
        const field = within(dialog).getByLabelText('Field of clause 1');
        await user.selectOptions(field, 'applicant.age');
        expect(within(dialog).queryByText(/may have no value/)).not.toBeInTheDocument();
        await user.selectOptions(field, 'applicant.nickname');
        expect(within(dialog).getByText(/may have no value/)).toBeInTheDocument();
    });

    it('saves an edit as a new version', async () => {
        const requests = serveLibrary(editor, (request, path) =>
            request.method === 'POST' && path.endsWith('/versions')
                ? json(201, { ...detail, latestVersion: 3 })
                : undefined,
        );
        const user = userEvent.setup();
        const { router } = renderApp('/conditions');
        await user.click(await screen.findByRole('link', { name: 'Edit Applicant is an adult' }));
        const dialog = await screen.findByRole('dialog', { name: 'Edit condition' });
        const value = await within(dialog).findByLabelText('Value of clause 1');
        expect(value).toHaveValue('18');
        await user.clear(value);
        await user.type(value, '21');
        await user.type(within(dialog).getByLabelText('Comment (optional)'), 'Raised');
        await user.click(within(dialog).getByRole('button', { name: 'Save new version' }));
        await waitFor(() => {
            expect(router.state.location.pathname).toBe('/conditions');
        });
        expect(await posts(requests)[0]?.clone().json()).toEqual({
            name: 'Applicant is an adult',
            description: null,
            match: 'all',
            clauses: [{ field: 'applicant.age', operator: 'gte', value: 21 }],
            comment: 'Raised',
        });
    });

    it('tries the definition on the example context with the entered values', async () => {
        const requests = serveLibrary(editor, (_, path) =>
            path.endsWith('/evaluate')
                ? json(200, { result: false, reason: 'applicant.age = 16, expected >= 18' })
                : undefined,
        );
        const user = userEvent.setup();
        renderApp('/conditions/applicant.is-adult');
        const dialog = await screen.findByRole('dialog', { name: 'Edit condition' });
        await user.type(await within(dialog).findByLabelText('applicant.age'), '16');
        await user.click(within(dialog).getByRole('button', { name: 'Run test' }));
        expect(await within(dialog).findByText('FALSE')).toBeInTheDocument();
        expect(within(dialog).getByText('applicant.age = 16, expected >= 18')).toBeInTheDocument();
        const body = (await posts(requests)[0]?.clone().json()) as {
            context: { applicant: { age: number; countryCode: string }; amount: number };
        };
        expect(body).toMatchObject({
            contextSchema: 'loan',
            match: 'all',
            clauses: adult.clauses,
        });
        expect(body.context.applicant).toMatchObject({ age: 16, countryCode: '' });
        expect(body.context.amount).toBe(0);

        // The answer belongs to the values it was asked with.
        await user.type(within(dialog).getByLabelText('applicant.age'), '0');
        expect(within(dialog).queryByText('FALSE')).not.toBeInTheDocument();
    });
});
