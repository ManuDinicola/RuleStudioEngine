import { act, fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Graph } from '@/canvas/types';
import * as downloads from '@/lib/download';
import { renderApp } from '@/test/app';
import { stubCanvas } from '@/test/canvas';
import { draftAnswer, serveEditor } from '@/test/editor';
import { gate, graph, rule } from '@/test/graph';
import { json } from '@/test/server';
import { editor, ruleSet } from '@/test/studio';

const validatePath = '/api/v1/rule-sets/loan/draft/validate';
const draftPath = '/api/v1/rule-sets/loan/draft';

type Handle = Parameters<typeof serveEditor>[3];

async function open(handle?: Handle, draft?: Graph) {
    const requests = serveEditor(editor, false, draft, handle);
    const { router, queryClient } = renderApp('/rule-sets/loan');
    const palette = await screen.findByRole('complementary', { name: 'Palette' });
    await within(palette).findByRole('button', { name: 'Add Has guarantor' });
    const sent = (method: string, path: string) =>
        requests.filter((r) => r.method === method && new URL(r.url).pathname === path);
    return { router, queryClient, sent, user: userEvent.setup() };
}

const button = (name: string) => screen.getByRole('button', { name });
const nodes = () => [...document.querySelectorAll<HTMLElement>('.react-flow__node')];
const lastNode = () => nodes().at(-1)?.dataset.id ?? '';
const tab = (name: RegExp) => screen.getByRole('tab', { name });
const pressSave = () => fireEvent.keyDown(window, { key: 's', ctrlKey: true });
const noUnsaved = () =>
    waitFor(() => {
        expect(screen.queryByText('Unsaved changes')).not.toBeInTheDocument();
    });

const twoRules = graph(
    [
        gate('n-and', 'and'),
        rule('n-a', 'loan.has-guarantor'),
        rule('n-b', 'applicant.is-blacklisted'),
    ],
    [
        ['n-and', 'decision'],
        ['n-a', 'n-and', 10],
        ['n-b', 'n-and', 20],
    ],
);

const problem = (nodeId: string | null, message: string, severity = 'error') => ({
    code: 'node-detached',
    severity,
    nodeId,
    message,
});

/** Connects the node to a target with "Output connects to". */
async function connect(user: UserEvent, id: string, option: string) {
    const target = nodes().find((node) => node.dataset.id === id);
    fireEvent.click(target ?? document.body);
    const panel = screen.getByRole('complementary', { name: 'Properties' });
    const list = await within(panel).findByRole('combobox', { name: 'Output connects to' });
    const found = within(list).getByRole<HTMLOptionElement>('option', { name: option });
    await user.selectOptions(list, found.value);
}

/** An answer that comes later, which the fetch stub passes on. */
const later = (answer: Promise<Response>) => answer as unknown as Response;

beforeEach(stubCanvas);

describe('problems and formula', () => {
    it('gives two code rules on an AND no problems and the formula A AND B', async () => {
        // The host finds a problem until the whole tree is connected.
        let latest: Graph | undefined;
        const { user } = await open((request, path) => {
            if (path !== validatePath) {
                return undefined;
            }
            return later(
                request
                    .clone()
                    .json()
                    .then((body: Graph) => {
                        latest = body;
                        const problems =
                            body.edges.length === 3 ? [] : [problem(null, 'Not finished.')];
                        return json(200, { problems });
                    }),
            );
        });
        await user.click(button('Add AND gate'));
        const and = lastNode();
        await user.click(button('Add Has guarantor'));
        const first = lastNode();
        await user.click(button('Add Is blacklisted'));
        const second = lastNode();
        await screen.findByRole('tab', { name: 'Problems (1)' }, { timeout: 3000 });

        await connect(user, and, 'Decision');
        await connect(user, first, 'AND');
        await connect(user, second, 'AND');

        await screen.findByRole('tab', { name: 'Problems (0)' }, { timeout: 3000 });
        expect(latest?.edges).toHaveLength(3);
        await user.click(tab(/Formula/));
        expect(screen.getByText('has-guarantor AND is-blacklisted')).toBeInTheDocument();
    });

    it('validates once, 500 ms after the last change', async () => {
        const { sent } = await open();
        await screen.findByRole('tab', { name: 'Problems (0)' });
        expect(sent('POST', validatePath)).toHaveLength(1);
        const pause = () => act(() => new Promise<void>((done) => setTimeout(done, 200)));
        for (const name of ['Add AND gate', 'Add OR gate', 'Add XOR gate']) {
            fireEvent.click(button(name));
            await pause();
        }
        expect(sent('POST', validatePath)).toHaveLength(1);
        await waitFor(
            () => {
                expect(sent('POST', validatePath)).toHaveLength(2);
            },
            { timeout: 2000 },
        );
        const body = (await sent('POST', validatePath)[1]?.json()) as Graph;
        expect(body.nodes).toHaveLength(4);
    });

    it('ignores the answer about an older graph', async () => {
        let first: ((response: Response) => void) | undefined;
        let calls = 0;
        const { sent } = await open((_, path) => {
            if (path !== validatePath) {
                return undefined;
            }
            return ++calls === 1
                ? later(
                      new Promise((done) => {
                          first = done;
                      }),
                  )
                : json(200, { problems: [] });
        });
        await waitFor(() => {
            expect(sent('POST', validatePath)).toHaveLength(1);
        });
        fireEvent.click(button('Add AND gate'));
        await screen.findByRole('tab', { name: 'Problems (0)' }, { timeout: 2000 });
        await act(async () => {
            first?.(json(200, { problems: [problem(null, 'Old.')] }));
            await new Promise<void>((done) => setTimeout(done, 20));
        });
        expect(tab(/Problems/)).toHaveAccessibleName('Problems (0)');
    });

    it('marks the nodes with errors and selects the node of a clicked problem', async () => {
        const problems = [problem('n-b', 'B is wrong.'), problem('n-a', 'A is old.', 'warning')];
        const { user } = await open(
            (_, path) => (path === validatePath ? json(200, { problems }) : undefined),
            twoRules,
        );
        await user.click(await screen.findByRole('tab', { name: 'Problems (2)' }));
        const marked = () => document.querySelectorAll('[data-node-error]');
        expect(marked()).toHaveLength(1);
        expect(marked()[0]?.closest('.react-flow__node')).toHaveAttribute('data-id', 'n-b');
        await user.click(screen.getByRole('button', { name: /B is wrong\./ }));
        expect(document.querySelector('.react-flow__node[data-id="n-b"]')).toHaveClass('selected');
    });

    it('says when the graph cannot be checked', async () => {
        const { user } = await open((_, path) =>
            path === validatePath
                ? json(502, { type: 'engine-unavailable', title: 'The engine does not answer.' })
                : undefined,
        );
        await user.click(tab(/Problems/));
        expect(await screen.findByText('The graph could not be checked.')).toBeInTheDocument();
        expect(tab(/Problems/)).toHaveAccessibleName('Problems');
    });
});

describe('saving', () => {
    it('saves with the entity tag it read, then with the new one, also by Ctrl+S', async () => {
        let saves = 0;
        const { sent, user } = await open((request, path) => {
            if (path !== draftPath || request.method !== 'PUT') {
                return undefined;
            }
            saves++;
            return draftAnswer(graph([]), `"${String(saves + 1)}"`);
        });
        expect(button('Save')).toBeDisabled();
        await user.click(button('Add AND gate'));
        await user.click(button('Save'));
        await noUnsaved();
        expect(sent('PUT', draftPath)[0]?.headers.get('If-Match')).toBe('"1"');
        expect(sent('PUT', draftPath)[0]?.headers.get('X-XSRF-TOKEN')).toBe('token-1');

        await user.click(button('Add OR gate'));
        // Also from a text box, where the browser would otherwise save the page.
        const search = screen.getByRole('searchbox', { name: 'Search the palette' });
        expect(fireEvent.keyDown(search, { key: 's', ctrlKey: true })).toBe(false);
        await waitFor(() => {
            expect(sent('PUT', draftPath)).toHaveLength(2);
        });
        expect(sent('PUT', draftPath)[1]?.headers.get('If-Match')).toBe('"2"');
        await noUnsaved();
        // Nothing to save.
        pressSave();
        expect(sent('PUT', draftPath)).toHaveLength(2);
    });

    it('shows why a save failed and keeps the changes', async () => {
        const { user } = await open((request, path) =>
            path === draftPath && request.method === 'PUT'
                ? json(409, { type: 'conflict', title: 'The rule set is archived.' })
                : undefined,
        );
        await user.click(button('Add AND gate'));
        await user.click(button('Save'));
        expect(await screen.findByText('The draft could not be saved.')).toBeInTheDocument();
        expect(screen.getByText('Unsaved changes')).toBeInTheDocument();
        expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    });

    it('offers the export and the reload when someone else saved first', async () => {
        const downloads: Blob[] = [];
        vi.spyOn(URL, 'createObjectURL').mockImplementation((blob) => {
            downloads.push(blob as Blob);
            return 'blob:graph';
        });
        vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
        let reads = 0;
        const { user, sent } = await open((request, path) => {
            if (path !== draftPath) {
                return undefined;
            }
            if (request.method === 'PUT') {
                return json(409, { type: 'draft-conflict', title: 'The draft changed.' });
            }
            return ++reads === 1 ? undefined : draftAnswer(twoRules, '"7"');
        });
        await user.click(button('Add AND gate'));
        await user.click(button('Save'));
        const dialog = await screen.findByRole('dialog', {
            name: 'Someone else saved this draft',
        });
        await user.click(within(dialog).getByRole('button', { name: 'Export my graph' }));
        const mine = JSON.parse((await downloads[0]?.text()) ?? '') as Graph;
        expect(mine.nodes).toHaveLength(2);
        expect(nodes()).toHaveLength(2);

        await user.click(within(dialog).getByRole('button', { name: 'Reload' }));
        await waitFor(() => {
            expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        });
        expect(nodes()).toHaveLength(4);
        await noUnsaved();
        expect(button('Undo')).toBeDisabled();
        await user.click(button('Add OR gate'));
        await user.click(button('Save'));
        await waitFor(() => {
            expect(sent('PUT', draftPath)).toHaveLength(2);
        });
        expect(sent('PUT', draftPath)[1]?.headers.get('If-Match')).toBe('"7"');
    });

    it('treats a first save refused after a publish as a conflict, and reloads', async () => {
        let published = false;
        const { user, sent } = await open((request, path) => {
            if (path !== draftPath) {
                return undefined;
            }
            if (request.method === 'PUT') {
                if (request.headers.get('If-Match') === '"new-1-1"') {
                    published = true;
                    return json(409, { type: 'draft-conflict', title: 'Draft conflict' });
                }
                return draftAnswer(graph([gate('n-9', 'or')]), '"3"');
            }
            return published
                ? draftAnswer(twoRules, '"new-2-2"')
                : draftAnswer(graph([]), '"new-1-1"');
        });
        await user.click(button('Add AND gate'));
        await user.click(button('Save'));
        const dialog = await screen.findByRole('dialog', {
            name: 'This rule set changed while you were editing',
        });
        expect(within(dialog).getByText(/published or retired a version/)).toBeInTheDocument();
        expect(within(dialog).getByRole('button', { name: 'Export my graph' })).toBeEnabled();
        await user.click(within(dialog).getByRole('button', { name: 'Reload' }));
        await waitFor(() => {
            expect(nodes()).toHaveLength(4);
        });
        await noUnsaved();
        await user.click(button('Add OR gate'));
        await user.click(button('Save'));
        await waitFor(() => {
            expect(sent('PUT', draftPath)).toHaveLength(2);
        });
        expect(sent('PUT', draftPath)[1]?.headers.get('If-Match')).toBe('"new-2-2"');
    });

    it('discards the draft after asking', async () => {
        let discarded = false;
        const { user, sent } = await open((request, path) => {
            if (path !== draftPath) {
                return undefined;
            }
            if (request.method === 'DELETE') {
                discarded = true;
                return new Response(null, { status: 204 });
            }
            return discarded ? draftAnswer(graph([]), '"new-0-0"') : undefined;
        }, twoRules);
        await user.click(button('Discard draft'));
        await user.click(
            within(screen.getByRole('dialog')).getByRole('button', { name: 'Discard draft' }),
        );
        await waitFor(() => {
            expect(nodes()).toHaveLength(1);
        });
        expect(sent('DELETE', draftPath)[0]?.headers.get('If-Match')).toBe('"1"');
        await waitFor(() => {
            expect(button('Discard draft')).toBeDisabled();
        });
    });
});

describe('leaving with unsaved changes', () => {
    const unload = () => {
        const event = new Event('beforeunload', { cancelable: true });
        window.dispatchEvent(event);
        return event.defaultPrevented;
    };

    it('warns before the page is closed, only while there are changes', async () => {
        const { user } = await open();
        expect(unload()).toBe(false);
        await user.click(button('Add AND gate'));
        expect(unload()).toBe(true);
        await user.click(button('Undo'));
        expect(unload()).toBe(false);
    });

    it('asks before another page of the app is opened', async () => {
        const { user, router } = await open();
        await user.click(button('Add AND gate'));
        await user.click(screen.getByRole('link', { name: 'C# rules' }));
        const dialog = await screen.findByRole('dialog', { name: 'Leave without saving?' });
        await user.click(within(dialog).getByRole('button', { name: 'Cancel' }));
        expect(router.state.location.pathname).toBe('/rule-sets/loan');
        expect(nodes()).toHaveLength(2);
        await user.click(screen.getByRole('link', { name: 'C# rules' }));
        await user.click(screen.getByRole('button', { name: 'Leave without saving' }));
        await waitFor(() => {
            expect(router.state.location.pathname).toBe('/code-rules');
        });
    });

    it('does not ask without changes', async () => {
        const { user, router } = await open();
        await user.click(screen.getByRole('link', { name: 'C# rules' }));
        await waitFor(() => {
            expect(router.state.location.pathname).toBe('/code-rules');
        });
    });
});

describe('a rule set that someone else archives', () => {
    async function openThenArchive(edit: boolean) {
        let archived = false;
        const opened = await open((_, path) =>
            path === '/api/v1/rule-sets/loan'
                ? json(200, { ...ruleSet('loan', { name: 'Loan', archived }), versions: [] })
                : undefined,
        );
        if (edit) {
            await opened.user.click(button('Add AND gate'));
        }
        archived = true;
        // As a read in the background does.
        await act(() =>
            opened.queryClient.invalidateQueries({ queryKey: ['rule-sets', 'loan'], exact: true }),
        );
        return opened;
    }

    const palette = () => screen.queryByRole('complementary', { name: 'Palette' });

    it('keeps the editor with unsaved changes, says so and offers them as a file', async () => {
        const download = vi.spyOn(downloads, 'downloadJson').mockImplementation(() => undefined);
        const { user } = await openThenArchive(true);
        const notice = await screen.findByRole('alert');
        expect(notice).toHaveTextContent('This rule set was archived');
        expect(nodes()).toHaveLength(2);
        expect(palette()).toBeInTheDocument();
        await user.click(within(notice).getByRole('button', { name: 'Export my graph' }));
        expect(download).toHaveBeenCalledWith('loan-graph.json', expect.anything());
        expect((download.mock.calls[0]?.[1] as Graph).nodes).toHaveLength(2);

        // With nothing left to lose, it is shown as an archived rule set is.
        await user.click(button('Undo'));
        await waitFor(() => {
            expect(palette()).not.toBeInTheDocument();
        });
        download.mockRestore();
    });

    it('shows it read-only when there is nothing to lose', async () => {
        await openThenArchive(false);
        await waitFor(() => {
            expect(palette()).not.toBeInTheDocument();
        });
        expect(screen.getByText('Archived')).toBeInTheDocument();
    });
});

describe('the JSON tab', () => {
    async function importText(user: UserEvent, text: string) {
        await user.click(tab(/JSON/));
        await user.click(button('Import'));
        const dialog = screen.getByRole('dialog', { name: 'Import a graph' });
        const box = await within(dialog).findByRole('textbox', { name: 'JSON to import' });
        fireEvent.change(box, { target: { value: text } });
        await user.click(within(dialog).getByRole('button', { name: 'Replace graph' }));
    }

    it('shows the graph, and replaces it by an import that can be undone', async () => {
        const { user } = await open();
        await user.click(tab(/JSON/));
        expect(screen.getByRole('region', { name: 'Graph JSON' })).toHaveTextContent(
            '"contextSchema": "loan-application"',
        );
        await importText(user, JSON.stringify(twoRules));
        await waitFor(() => {
            expect(nodes()).toHaveLength(4);
        });
        expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        await user.click(button('Undo'));
        expect(nodes()).toHaveLength(1);
    });

    it('keeps the graph when the text cannot be imported', async () => {
        const { user } = await open();
        await importText(user, JSON.stringify({ ...twoRules, contextSchema: 'order' }));
        expect(await screen.findByText(/context schema “order”/)).toBeInTheDocument();
        expect(nodes()).toHaveLength(1);
    });

    it('imports a definition only when its conditions are the ones in the library', async () => {
        const { user } = await open();
        const definition = (value: number) =>
            JSON.stringify({
                contextSchema: 'loan-application',
                expression: {
                    kind: 'condition',
                    condition: {
                        id: 'applicant.is-adult',
                        version: 2,
                        match: 'all',
                        clauses: [{ field: 'applicant.age', operator: 'gte', value }],
                    },
                },
            });
        await importText(user, definition(21));
        expect(await screen.findByText(/differs from the library/)).toBeInTheDocument();
        expect(nodes()).toHaveLength(1);
        fireEvent.change(screen.getByRole('textbox'), { target: { value: definition(18) } });
        await user.click(button('Replace graph'));
        await waitFor(() => {
            expect(nodes()).toHaveLength(2);
        });
    });
});
