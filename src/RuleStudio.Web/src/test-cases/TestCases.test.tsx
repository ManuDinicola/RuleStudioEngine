import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it } from 'vitest';
import { renderApp } from '@/test/app';
import { stubCanvas } from '@/test/canvas';
import { serveEditor } from '@/test/editor';
import { graph, rule } from '@/test/graph';
import { json } from '@/test/server';
import { editor, ruleSet } from '@/test/studio';

const casesPath = '/api/v1/rule-sets/loan/test-cases';
const draft = graph([rule('n-a', 'loan.has-guarantor')], [['n-a', 'decision']]);

// The large number must reach the editor and the host as the host wrote it.
const listBody = `[
 {"id":"c1","name":"Adult","context":{"age":12345678901234567890},"expectedDecision":true,
  "updatedAt":"2026-11-28T10:00:00Z","updatedBy":"eve"},
 {"id":"c2","name":"Child","context":{"age":3},"expectedDecision":false,
  "updatedAt":"2026-11-28T10:00:00Z","updatedBy":"eve"}]`;

const summary = {
    passed: 1,
    failed: 1,
    results: [
        { caseId: 'c1', name: 'Adult', expected: true, actual: true, passed: true },
        { caseId: 'c2', name: 'Child', expected: false, passed: false, error: 'age: required' },
    ],
};

const version = {
    version: 2,
    status: 'Retired',
    publishedBy: 'pat',
    publishedAt: '2026-11-01T10:00:00Z',
    comment: 'second',
    broken: false,
};

type Handle = (request: Request, path: string) => Response | undefined;

const noAnswer: Handle = () => undefined;

async function open({ user: who = editor, archived = false, own = noAnswer } = {}) {
    const requests = serveEditor(who, archived, draft, (request, path) => {
        const answer = own(request, path);
        if (answer) {
            return answer;
        }
        if (path === casesPath && request.method === 'GET') {
            return new Response(listBody, { headers: { 'Content-Type': 'application/json' } });
        }
        if (path === '/api/v1/rule-sets/loan') {
            return json(200, { ...ruleSet('loan', { archived }), versions: [version] });
        }
        if (path === '/api/v1/catalog/context-schemas') {
            return json(200, [{ id: 'loan-application', name: 'Loan', jsonSchema: {} }]);
        }
        if (path === `${casesPath}/run`) {
            return json(200, summary);
        }
        if (path === casesPath) {
            return json(201, {});
        }
        if (path.startsWith(`${casesPath}/`)) {
            return request.method === 'DELETE'
                ? new Response(null, { status: 204 })
                : json(200, {});
        }
        return undefined;
    });
    renderApp('/rule-sets/loan');
    const user = userEvent.setup();
    await user.click(await screen.findByRole('tab', { name: 'Test cases (2)' }));
    const sent = (method: string, path: string) =>
        requests.find((r) => r.method === method && new URL(r.url).pathname === path);
    const lists = () =>
        requests.filter((r) => r.method === 'GET' && new URL(r.url).pathname === casesPath).length;
    return { user, requests, sent, lists };
}

const row = (name: string) => screen.getByRole('row', { name: new RegExp(`^${name}`) });
const press = (name: string) => screen.getByRole('button', { name });
const type = (box: HTMLElement, value: string) => fireEvent.change(box, { target: { value } });
const contextBox = () =>
    screen.findByRole<HTMLTextAreaElement>('textbox', { name: 'Test context (JSON)' });

beforeEach(stubCanvas);

describe('test cases tab', () => {
    it('keeps the numbers of a context as written when the list is read again', async () => {
        // The second answer differs: only then does the query library rebuild what it holds.
        let answers = 0;
        const { user, lists } = await open({
            own: (request, path) =>
                path === casesPath && request.method === 'GET'
                    ? new Response(
                          answers++ === 0
                              ? listBody
                              : listBody.replace('12345678901234567890', '12345678901234567891'),
                          { headers: { 'Content-Type': 'application/json' } },
                      )
                    : undefined,
        });
        await user.click(press('Delete Child'));
        await user.click(
            within(await screen.findByRole('dialog')).getByRole('button', { name: 'Delete' }),
        );
        await waitFor(() => {
            expect(lists()).toBe(2);
        });
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).toBeNull();
        });

        await user.click(press('Edit Adult'));

        expect((await contextBox()).value).toBe(
            ['{', '  "age": 12345678901234567891', '}'].join('\n'),
        );
    });

    it('lists the cases with their expected decision, not run yet', async () => {
        await open();
        expect(row('Adult')).toHaveTextContent(/TRUE.*Not run/);
        expect(row('Child')).toHaveTextContent(/FALSE.*Not run/);
    });

    it('adds a case with the context as typed, and reads the list again', async () => {
        const { user, sent, lists } = await open();
        await user.click(press('Add test case'));
        const dialog = await screen.findByRole('dialog', { name: 'Add test case' });
        expect(within(dialog).getByText(/Use fictitious data only/)).toBeInTheDocument();
        type(within(dialog).getByRole('textbox', { name: 'Name' }), ' New one ');
        await user.selectOptions(
            within(dialog).getByRole('combobox', { name: 'Expected decision' }),
            'FALSE',
        );
        type(await contextBox(), '{"age":9.00000000000000000001}');
        await user.click(within(dialog).getByRole('button', { name: 'Save test case' }));
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        });
        expect(await sent('POST', casesPath)?.text()).toBe(
            '{"name":"New one","expectedDecision":false,"context":{"age":9.00000000000000000001}}',
        );
        await waitFor(() => {
            expect(lists()).toBe(2);
        });
    });

    it('keeps a typed context on Escape and on a click beside the dialog', async () => {
        const { user } = await open();
        await user.click(press('Add test case'));
        const dialog = await screen.findByRole('dialog', { name: 'Add test case' });
        type(await contextBox(), '{"age":41}');
        await user.keyboard('{Escape}');
        // Radix listens for a pointer beside the dialog from the next task on.
        await new Promise((done) => setTimeout(done, 0));
        fireEvent.pointerDown(document.body);
        fireEvent.click(document.body);
        expect(screen.getByRole('dialog', { name: 'Add test case' })).toBeInTheDocument();
        expect((await contextBox()).value).toBe('{"age":41}');
        expect(within(dialog).getByText(/Cancel to discard/)).toBeInTheDocument();
        await user.click(within(dialog).getByRole('button', { name: 'Cancel' }));
        expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    });

    it('closes on Escape when nothing was typed', async () => {
        const { user } = await open();
        await user.click(press('Edit Adult'));
        await screen.findByRole('dialog');
        await user.keyboard('{Escape}');
        expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    });

    it('stays open while the case is being saved', async () => {
        const { user } = await open({
            own: (request) =>
                request.method === 'PUT'
                    ? (new Promise<Response>(() => undefined) as unknown as Response)
                    : undefined,
        });
        await user.click(press('Edit Child'));
        await user.click(press('Save test case'));
        await user.keyboard('{Escape}');
        expect(screen.getByRole('dialog')).toBeInTheDocument();
        expect(press('Cancel')).toBeDisabled();
        expect(screen.queryByRole('button', { name: 'Close' })).not.toBeInTheDocument();
    });

    it('does not send a context that is not a JSON object', async () => {
        const { user, sent } = await open();
        await user.click(press('Edit Adult'));
        type(await contextBox(), '[1]');
        await user.click(press('Save test case'));
        expect(await screen.findByRole('alert')).toHaveTextContent(
            'The context must be a JSON object.',
        );
        expect(sent('PUT', `${casesPath}/c1`)).toBeUndefined();
    });

    it('edits a case without rounding the numbers of its context', async () => {
        const { user, sent } = await open();
        await user.click(press('Edit Adult'));
        const box = await contextBox();
        expect(box.value).toContain('12345678901234567890');
        type(screen.getByRole('textbox', { name: 'Name' }), 'Grown-up');
        await user.click(press('Save test case'));
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        });
        const body = await sent('PUT', `${casesPath}/c1`)?.text();
        expect(body).toContain('"name":"Grown-up","expectedDecision":true');
        expect(body).toContain('12345678901234567890');
    });

    it('says why a case could not be saved', async () => {
        const { user } = await open({
            own: (request) =>
                request.method === 'PUT'
                    ? json(409, { type: 'conflict', title: 'Conflict', detail: 'Name taken.' })
                    : undefined,
        });
        await user.click(press('Edit Child'));
        await user.click(press('Save test case'));
        expect(await screen.findByText('Name taken.')).toBeInTheDocument();
    });

    it('deletes a case after asking', async () => {
        const { user, sent, lists } = await open();
        await user.click(press('Delete Child'));
        expect(sent('DELETE', `${casesPath}/c2`)).toBeUndefined();
        await user.click(
            within(screen.getByRole('dialog')).getByRole('button', { name: 'Delete' }),
        );
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        });
        expect(sent('DELETE', `${casesPath}/c2`)).toBeDefined();
        await waitFor(() => {
            expect(lists()).toBe(2);
        });
    });

    it('runs all against the draft and shows each result', async () => {
        const { user, sent } = await open();
        await user.click(press('Run all'));
        expect(await screen.findByText('1 passed, 1 failed')).toBeInTheDocument();
        expect(row('Adult')).toHaveTextContent('Passed');
        expect(row('Child')).toHaveTextContent('Failed: age: required');
        expect(new URL(sent('POST', `${casesPath}/run`)?.url ?? '').search).toBe('');
    });

    it('runs all against a chosen version, and forgets the results of another target', async () => {
        const { user, sent } = await open({
            own: (_, path) =>
                path === `${casesPath}/run`
                    ? json(200, {
                          passed: 0,
                          failed: 1,
                          results: [
                              {
                                  caseId: 'c1',
                                  name: 'Adult',
                                  expected: true,
                                  actual: false,
                                  passed: false,
                              },
                          ],
                      })
                    : undefined,
        });
        const target = screen.getByRole('combobox', { name: 'Run against' });
        await user.selectOptions(target, 'Version 2 (retired)');
        await user.click(press('Run all'));
        expect(await screen.findByText('0 passed, 1 failed')).toBeInTheDocument();
        expect(row('Adult')).toHaveTextContent('Failed: decided FALSE');
        expect(new URL(sent('POST', `${casesPath}/run`)?.url ?? '').search).toBe('?version=2');
        await user.selectOptions(target, 'Draft (as saved)');
        expect(row('Adult')).toHaveTextContent('Not run');
        expect(screen.queryByText('0 passed, 1 failed')).not.toBeInTheDocument();
    });

    it('lists the problems of a draft that cannot run', async () => {
        const { user } = await open({
            own: (_, path) =>
                path === `${casesPath}/run`
                    ? json(422, {
                          type: 'graph-invalid',
                          title: 'Invalid graph',
                          problems: [{ message: 'The Decision has no input.' }],
                      })
                    : undefined,
        });
        await user.click(press('Run all'));
        expect(await screen.findByText('The Decision has no input.')).toBeInTheDocument();
    });

    it('says that unsaved changes are not run', async () => {
        const { user } = await open();
        const hint = /not saved are not included/;
        expect(screen.queryByText(hint)).not.toBeInTheDocument();
        await user.click(press('Add AND gate'));
        expect(screen.getByText(hint)).toBeInTheDocument();
    });

    it.each([
        ['a Viewer', { ...editor, canEdit: false }, false],
        ['an archived rule set', editor, true],
    ])('lets %s run tests, without any way to change them', async (_, who, archived) => {
        const { user } = await open({ user: who, archived });
        await user.click(press('Run all'));
        expect(await screen.findByText('1 passed, 1 failed')).toBeInTheDocument();
        const writes = { name: /^(Add|Edit|Delete|Save)/ };
        expect(screen.queryByRole('button', writes)).not.toBeInTheDocument();

        await user.click(screen.getByRole('tab', { name: 'Test run' }));
        const context = await contextBox();
        await waitFor(() => {
            expect(context.value).not.toBe('');
        });
        expect(screen.getByText('Use fictitious data only.')).toBeInTheDocument();
        expect(press('Run')).toBeEnabled();
        expect(screen.queryByRole('button', writes)).not.toBeInTheDocument();
    });

    it('draws a test run of a Viewer on the read-only diagram', async () => {
        const { user } = await open({
            user: { ...editor, canEdit: false },
            own: (_, path) =>
                path === '/api/v1/rule-sets/loan/draft/test-run'
                    ? json(200, {
                          decision: true,
                          durationMs: 1,
                          nodes: [{ nodeId: 'n-a', result: 'Satisfied' }],
                      })
                    : undefined,
        });
        await user.click(screen.getByRole('tab', { name: 'Test run' }));
        const context = await contextBox();
        type(context, '{}');
        await user.click(press('Run'));
        expect(await screen.findByText('Decision: TRUE')).toBeInTheDocument();
        expect(document.querySelector('[data-id="n-a"] [data-result="Satisfied"]')).not.toBeNull();
    });
});
