import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Graph } from '@/canvas/types';
import { downloadText } from '@/lib/download';
import { renderApp } from '@/test/app';
import { stubCanvas } from '@/test/canvas';
import { draftAnswer, serveEditor } from '@/test/editor';
import { gate, graph, rule } from '@/test/graph';
import { json, me } from '@/test/server';
import { editor, ruleSet } from '@/test/studio';

vi.mock('@/lib/download', () => ({ downloadJson: vi.fn(), downloadText: vi.fn() }));

const publisher = { ...editor, canPublish: true };
const base = '/api/v1/rule-sets/loan';

const pair = (operator: string) =>
    graph(
        [
            gate('n-g', operator),
            rule('n-a', 'loan.has-guarantor'),
            rule('n-b', 'applicant.is-blacklisted'),
        ],
        [
            ['n-g', 'decision'],
            ['n-a', 'n-g', 10],
            ['n-b', 'n-g', 20],
        ],
    );

function summary(version: number, status = 'Published', broken = false) {
    return {
        version,
        status,
        publishedBy: 'pat',
        publishedAt: '2026-11-01T10:00:00Z',
        comment: `Comment ${String(version)}`,
        broken,
    };
}

function versionOf(version: number, drawn: Graph) {
    return json(200, {
        ...summary(version),
        contextSchema: drawn.contextSchema,
        evaluationMode: drawn.evaluationMode,
        graph: drawn,
        expression: {},
    });
}

interface Options {
    user?: typeof me;
    versions?: ReturnType<typeof summary>[];
    hasDraft?: boolean;
    archived?: boolean;
    handle?: (request: Request, path: string) => Response | undefined;
}

/** The history of `loan`: v3 is `a OR b`, the others `a AND b`, the draft `a XOR b`. */
async function open({
    user = publisher,
    versions = [summary(3), summary(2), summary(1, 'Retired')],
    hasDraft = false,
    archived = false,
    handle,
}: Options = {}) {
    const requests = serveEditor(user, archived, pair('xor'), (request, path) => {
        const own = handle?.(request, path);
        if (own) {
            return own;
        }
        if (path === base && request.method === 'GET') {
            return json(200, {
                ...ruleSet('loan', {
                    name: 'Loan',
                    archived,
                    hasDraft,
                    activeVersion:
                        versions.find((known) => known.status === 'Published')?.version ?? null,
                }),
                versions,
            });
        }
        const read = /\/versions\/(\d+)$/.exec(path)?.[1];
        return read === undefined
            ? undefined
            : versionOf(Number(read), pair(read === '3' ? 'or' : 'and'));
    });
    const { router } = renderApp('/rule-sets/loan/history');
    await screen.findByRole('table', { name: 'Version history' });
    const sent = (method: string, path: string) =>
        requests.filter((r) => r.method === method && new URL(r.url).pathname === path);
    return { router, sent, user: userEvent.setup() };
}

const row = (version: number) =>
    within(screen.getByRole('row', { name: new RegExp(`^v${String(version)} `) }));

const actionNames = (version: number) =>
    [...row(version).queryAllByRole('button'), ...row(version).queryAllByRole('link')]
        .map((control) => control.getAttribute('aria-label'))
        .sort();

beforeEach(stubCanvas);

describe('the history actions', () => {
    it('hide what a Viewer cannot do', async () => {
        await open({ user: me });
        expect(actionNames(2)).toEqual(['Compare v2', 'Export v2', 'View v2']);
    });

    it('offer an Editor to restore, and a Publisher to retire a published version', async () => {
        await open();
        expect(actionNames(2)).toEqual([
            'Compare v2',
            'Export v2',
            'Restore v2 as draft',
            'Retire v2',
            'View v2',
        ]);
        expect(row(1).queryByRole('button', { name: 'Retire v1' })).not.toBeInTheDocument();
    });

    it('change nothing in an archived rule set', async () => {
        await open({ archived: true });
        expect(actionNames(2)).toEqual(['Compare v2', 'Export v2', 'View v2']);
    });

    it.each([
        [3, [summary(3), summary(2, 'Retired'), summary(1)], 'v1 becomes the active version.'],
        [2, [summary(3), summary(2), summary(1)], 'v3 stays the active version.'],
        [
            1,
            [summary(2, 'Retired'), summary(1)],
            'The rule set then has no active version: the engine no longer answers for it.',
        ],
    ])('say which version is active after retiring v%i', async (version, versions, outcome) => {
        const { user } = await open({ versions });
        await user.click(row(version).getByRole('button', { name: `Retire v${String(version)}` }));
        const dialog = await screen.findByRole('dialog');
        expect(dialog).toHaveAccessibleDescription(
            `The rules engine no longer uses this version. ${outcome}`,
        );
    });

    it('retire with a comment and report what is active', async () => {
        const path = `${base}/versions/3/retire`;
        const { user, sent } = await open({
            handle: (_, asked) => (asked === path ? json(200, { activeVersion: 2 }) : undefined),
        });
        await user.click(row(3).getByRole('button', { name: 'Retire v3' }));
        const dialog = await screen.findByRole('dialog');
        const confirm = within(dialog).getByRole('button', { name: 'Retire' });
        expect(confirm).toBeDisabled();
        await user.type(within(dialog).getByRole('textbox', { name: 'Comment' }), 'Wrong limit');
        await user.click(confirm);
        expect(await screen.findByText('v3 is retired. v2 is active.')).toBeInTheDocument();
        expect(await sent('POST', path)[0]?.clone().json()).toEqual({ comment: 'Wrong limit' });
    });

    it('show why a retire was refused', async () => {
        const { user } = await open({
            handle: (_, path) =>
                path.endsWith('/retire')
                    ? json(409, { type: 'conflict', title: 'Conflict', detail: 'Already retired.' })
                    : undefined,
        });
        await user.click(row(3).getByRole('button', { name: 'Retire v3' }));
        const dialog = await screen.findByRole('dialog');
        await user.type(within(dialog).getByRole('textbox', { name: 'Comment' }), 'Wrong limit');
        await user.click(within(dialog).getByRole('button', { name: 'Retire' }));
        expect(await within(dialog).findByText('Already retired.')).toBeInTheDocument();
    });

    it('restore without a question when there is no draft', async () => {
        const path = `${base}/versions/2/restore`;
        const { user, sent, router } = await open({
            handle: (_, asked) => {
                if (asked === `${base}/draft`) {
                    return draftAnswer(pair('and'), '"new-2-2"');
                }
                return asked === path ? draftAnswer(pair('and'), '"7"') : undefined;
            },
        });
        await user.click(row(2).getByRole('button', { name: 'Restore v2 as draft' }));
        await waitFor(() => {
            expect(router.state.location.pathname).toBe('/rule-sets/loan');
        });
        expect(sent('POST', path)[0]?.headers.get('If-Match')).toBe('"new-2-2"');
    });

    it('ask before a restore replaces a draft', async () => {
        const path = `${base}/versions/2/restore`;
        const { user, sent, router } = await open({
            hasDraft: true,
            handle: (_, asked) => (asked === path ? draftAnswer(pair('and'), '"7"') : undefined),
        });
        await user.click(row(2).getByRole('button', { name: 'Restore v2 as draft' }));
        const dialog = await screen.findByRole('dialog', { name: 'Replace the draft?' });
        expect(sent('POST', path)).toHaveLength(0);
        await user.click(within(dialog).getByRole('button', { name: 'Replace the draft' }));
        await waitFor(() => {
            expect(router.state.location.pathname).toBe('/rule-sets/loan');
        });
        expect(sent('POST', path)[0]?.headers.get('If-Match')).toBe('"1"');
    });

    it('compare a version with the active one and with the draft', async () => {
        const { user } = await open({ hasDraft: true });
        await user.click(row(2).getByRole('button', { name: 'Compare v2' }));
        const dialog = await screen.findByRole('dialog', { name: 'Compare v2' });
        const marked = (tag: string) =>
            [...dialog.querySelectorAll(`[data-diff] ${tag}`)].map((part) => part.textContent);
        await waitFor(() => {
            expect(marked('del')).toEqual(['AND']);
        });
        expect(marked('ins')).toEqual(['OR']);
        await user.selectOptions(
            within(dialog).getByRole('combobox', { name: 'Compare with' }),
            'draft',
        );
        await waitFor(() => {
            expect(marked('ins')).toEqual(['XOR']);
        });
    });

    it('say when two formulas read the same', async () => {
        const { user } = await open({ versions: [summary(2), summary(1)] });
        await user.click(row(1).getByRole('button', { name: 'Compare v1' }));
        expect(await screen.findByText(/The formulas read the same/)).toBeInTheDocument();
    });

    it('export a version as the host wrote it', async () => {
        const raw = '{"id":"loan","version":2,"limit":1.00000000000000000001}';
        const { user, sent } = await open({
            handle: (_, path) =>
                path === `${base}/export`
                    ? new Response(raw, { headers: { 'Content-Type': 'application/json' } })
                    : undefined,
        });
        await user.click(row(2).getByRole('button', { name: 'Export v2' }));
        await waitFor(() => {
            expect(downloadText).toHaveBeenCalledWith('loan-v2.json', raw);
        });
        expect(sent('GET', `${base}/export`)[0]?.url).toContain('version=2');
    });

    it('mark a broken version', async () => {
        await open({ versions: [summary(2, 'Published', true)] });
        expect(row(2).getByText('Broken')).toBeInTheDocument();
    });
});

describe('the version page', () => {
    it('shows the diagram and the formula of that version, read only', async () => {
        const { user, router } = await open({
            user: me,
            versions: [summary(3), summary(2, 'Published', true)],
        });
        await user.click(row(2).getByRole('link', { name: 'View v2' }));
        const formula = await screen.findByRole('region', { name: 'Formula' });
        await waitFor(() => {
            expect(formula).toHaveTextContent('has-guarantor AND is-blacklisted');
        });
        expect(router.state.location.pathname).toBe('/rule-sets/loan/versions/2');
        expect(screen.getByText('Comment 2')).toBeInTheDocument();
        expect(await screen.findByText('Broken')).toBeInTheDocument();
        expect(document.querySelectorAll('.react-flow__node')).toHaveLength(4);
        expect(screen.queryByRole('complementary', { name: 'Palette' })).not.toBeInTheDocument();
    });
});
