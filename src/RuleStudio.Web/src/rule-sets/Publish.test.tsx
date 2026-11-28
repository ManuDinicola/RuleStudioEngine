import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { beforeEach, describe, expect, it } from 'vitest';
import { renderApp } from '@/test/app';
import { stubCanvas } from '@/test/canvas';
import { draftAnswer, serveEditor } from '@/test/editor';
import { gate, graph } from '@/test/graph';
import { json } from '@/test/server';
import { editor } from '@/test/studio';

const publisher = {
    ...editor,
    roles: [...editor.roles, 'RuleStudio.Publisher'],
    canPublish: true,
    fourEyes: false,
};
const draftPath = '/api/v1/rule-sets/loan/draft';
const publishPath = '/api/v1/rule-sets/loan/publish';

type Handle = Parameters<typeof serveEditor>[3];

async function open(handle?: Handle, user = publisher) {
    const requests = serveEditor(user, false, graph([]), handle);
    renderApp('/rule-sets/loan');
    const palette = await screen.findByRole('complementary', { name: 'Palette' });
    await within(palette).findByRole('button', { name: 'Add Has guarantor' });
    const sent = (method: string, path: string) =>
        requests.filter((r) => r.method === method && new URL(r.url).pathname === path);
    return { sent, requests, user: userEvent.setup() };
}

async function openDialog(user: UserEvent) {
    await user.click(screen.getByRole('button', { name: 'Publish' }));
    return screen.findByRole('dialog', { name: 'Publish this draft' });
}

async function publish(user: UserEvent, dialog: HTMLElement, button = 'Publish') {
    await user.type(within(dialog).getByRole('textbox', { name: 'Comment' }), 'New limits');
    await user.click(within(dialog).getByRole('button', { name: button }));
}

const addGate = (user: UserEvent) =>
    user.click(screen.getByRole('button', { name: 'Add AND gate' }));

const refuse =
    (status: number, body: object): Handle =>
    (_, path) =>
        path === publishPath ? json(status, body) : undefined;

beforeEach(stubCanvas);

describe('publishing', () => {
    it('is offered to Publishers only', async () => {
        await open(undefined, { ...publisher, canPublish: false });
        expect(screen.queryByRole('button', { name: 'Publish' })).not.toBeInTheDocument();
    });

    it('needs a comment of five characters', async () => {
        const { user } = await open();
        const dialog = await openDialog(user);
        const confirm = within(dialog).getByRole('button', { name: 'Publish' });
        const comment = within(dialog).getByRole('textbox', { name: 'Comment' });
        await user.type(comment, ' abcd ');
        expect(confirm).toBeDisabled();
        await user.type(comment, 'e');
        expect(confirm).toBeEnabled();
    });

    it('sends the tag of the stored draft, then shows the new version', async () => {
        const { user, sent } = await open((_, path) =>
            path === publishPath ? json(201, { version: 3 }) : undefined,
        );
        const dialog = await openDialog(user);
        await publish(user, dialog);
        expect(await within(dialog).findByText('Published as v3.')).toBeInTheDocument();
        expect(await sent('POST', publishPath)[0]?.clone().json()).toEqual({
            draftEtag: '"1"',
            comment: 'New limits',
        });
        expect(sent('PUT', draftPath)).toHaveLength(0);
        // The editor reads what a draft would start from now.
        await waitFor(() => {
            expect(sent('GET', draftPath).length).toBeGreaterThan(1);
        });
    });

    it('saves unsaved changes first, after saying so', async () => {
        const { user, sent, requests } = await open((request, path) => {
            if (path === draftPath && request.method === 'PUT') {
                return draftAnswer(graph([gate('n-1', 'and')]), '"2"');
            }
            return path === publishPath ? json(201, { version: 1 }) : undefined;
        });
        await addGate(user);
        const dialog = await openDialog(user);
        expect(within(dialog).getByText(/saved first/)).toBeInTheDocument();
        await publish(user, dialog, 'Save and publish');
        await within(dialog).findByText('Published as v1.');
        expect(await sent('POST', publishPath)[0]?.clone().json()).toMatchObject({
            draftEtag: '"2"',
        });
        const writes = requests.filter(
            (r) => r.method === 'PUT' || new URL(r.url).pathname === publishPath,
        );
        expect(writes.map((r) => r.method)).toEqual(['PUT', 'POST']);
    });

    it('stores a draft first when there is none', async () => {
        let stored = false;
        const { user, sent } = await open((request, path) => {
            if (path === draftPath) {
                stored ||= request.method === 'PUT';
                return draftAnswer(graph([]), stored ? '"2"' : '"new-1-1"');
            }
            return path === publishPath ? json(201, { version: 2 }) : undefined;
        });
        const dialog = await openDialog(user);
        await publish(user, dialog, 'Save and publish');
        await within(dialog).findByText('Published as v2.');
        expect(sent('PUT', draftPath)[0]?.headers.get('If-Match')).toBe('"new-1-1"');
    });

    it('does not save and publish under four eyes, which could only be refused', async () => {
        const { user, sent } = await open(undefined, { ...publisher, fourEyes: true });
        await addGate(user);
        const dialog = await openDialog(user);
        expect(within(dialog).getByText(/another Publisher/)).toBeInTheDocument();
        expect(within(dialog).getByText(/undo or discard/i)).toBeInTheDocument();
        const comment = within(dialog).getByRole('textbox', { name: 'Comment' });
        await user.type(comment, 'New limits');
        expect(within(dialog).getByRole('button', { name: 'Save and publish' })).toBeDisabled();
        fireEvent.submit(comment.closest('form') ?? document.body);
        expect(sent('PUT', draftPath)).toHaveLength(0);
        expect(sent('POST', publishPath)).toHaveLength(0);
        expect(within(dialog).getByRole('button', { name: 'Cancel' })).toBeEnabled();
    });

    it('publishes the stored draft under four eyes when nothing has to be saved', async () => {
        const { user } = await open(undefined, { ...publisher, fourEyes: true });
        const dialog = await openDialog(user);
        await user.type(within(dialog).getByRole('textbox', { name: 'Comment' }), 'New limits');
        expect(within(dialog).getByRole('button', { name: 'Publish' })).toBeEnabled();
    });

    it('shows the problems of a refused graph', async () => {
        const { user } = await open(
            refuse(422, {
                type: 'graph-invalid',
                title: 'Graph invalid',
                problems: [
                    {
                        code: 'decision-no-input',
                        severity: 'error',
                        nodeId: 'decision',
                        message: 'The decision has no input.',
                    },
                ],
            }),
        );
        const dialog = await openDialog(user);
        await publish(user, dialog);
        expect(await within(dialog).findByText('The decision has no input.')).toBeInTheDocument();
    });

    it('shows the failed test cases', async () => {
        const { user } = await open(
            refuse(422, {
                type: 'tests-failed',
                title: 'Tests failed',
                results: [
                    { caseId: '1', name: 'Adult', expected: true, actual: true, passed: true },
                    { caseId: '2', name: 'Minor', expected: false, actual: true, passed: false },
                    {
                        caseId: '3',
                        name: 'No age',
                        expected: false,
                        passed: false,
                        error: 'Rule failed.',
                    },
                ],
            }),
        );
        const dialog = await openDialog(user);
        await publish(user, dialog);
        const list = await within(dialog).findByRole('list', { name: 'Failed test cases' });
        expect(
            within(list)
                .getAllByRole('listitem')
                .map((item) => item.textContent),
        ).toEqual([
            'Minor: expected FALSE. Failed: decided TRUE',
            'No age: expected FALSE. Failed: Rule failed.',
        ]);
    });

    it.each([
        [422, 'tests-required', 'Add at least one test case.'],
        [403, 'four-eyes-required', 'You saved this draft last.'],
        [502, 'engine-unavailable', 'The engine does not answer.'],
        [409, 'conflict', 'The rule set is archived.'],
    ])('shows the %i refusal %s', async (status, type, detail) => {
        const { user } = await open(refuse(status, { type, title: type, detail }));
        const dialog = await openDialog(user);
        await publish(user, dialog);
        expect(await within(dialog).findByText(detail)).toBeInTheDocument();
        expect(within(dialog).getByText('The draft was not published.')).toBeInTheDocument();
    });

    it('offers a reload when someone else saved the draft', async () => {
        const { user, sent } = await open(
            refuse(409, { type: 'draft-conflict', title: 'Conflict', detail: 'Stale.' }),
        );
        const dialog = await openDialog(user);
        await publish(user, dialog);
        expect(await within(dialog).findByText(/changed since you opened it/)).toBeInTheDocument();
        const reads = sent('GET', draftPath).length;
        fireEvent.click(within(dialog).getByRole('button', { name: 'Reload' }));
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        });
        expect(sent('GET', draftPath).length).toBeGreaterThan(reads);
    });

    it('leaves a conflict of the save to the conflict dialog and does not publish', async () => {
        const { user, sent } = await open((request, path) =>
            path === draftPath && request.method === 'PUT'
                ? json(409, { type: 'draft-conflict', title: 'Conflict' })
                : undefined,
        );
        await addGate(user);
        const dialog = await openDialog(user);
        await publish(user, dialog, 'Save and publish');
        expect(
            await screen.findByRole('dialog', { name: 'Someone else saved this draft' }),
        ).toBeInTheDocument();
        expect(sent('POST', publishPath)).toHaveLength(0);
    });
});
