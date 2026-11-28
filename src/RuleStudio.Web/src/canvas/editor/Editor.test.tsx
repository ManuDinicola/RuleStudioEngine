import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it } from 'vitest';
import { renderApp } from '@/test/app';
import { stubCanvas } from '@/test/canvas';
import { adult, codeRules, graph } from '@/test/graph';
import { json } from '@/test/server';
import { editor, ruleSet, serveStudio } from '@/test/studio';
import { dragType } from './palette-items';

const otherSchema = {
    ...codeRules[0],
    id: 'order.is-big',
    displayName: 'Order is big',
    contextSchema: 'order',
};

function serve(user = editor, archived = false) {
    return serveStudio({
        user,
        handle: (_, path) => {
            switch (path) {
                case '/api/v1/catalog/code-rules':
                    return json(200, [...codeRules, otherSchema]);
                case '/api/v1/conditions':
                    return json(200, [{ ...adult, latestVersion: adult.version }]);
                case '/api/v1/conditions/applicant.is-adult':
                    return json(200, { id: adult.id, name: adult.name, versions: [adult] });
                case '/api/v1/rule-sets/loan':
                    return json(200, {
                        ...ruleSet('loan', { name: 'Loan', archived }),
                        versions: [],
                    });
                case '/api/v1/rule-sets/loan/draft':
                    return json(200, {
                        graph: graph([]),
                        basedOnVersion: null,
                        updatedAt: null,
                        updatedBy: null,
                        exists: true,
                    });
                default:
                    return undefined;
            }
        },
    });
}

async function open() {
    const requests = serve();
    renderApp('/rule-sets/loan');
    const palette = await screen.findByRole('complementary', { name: 'Palette' });
    await within(palette).findByRole('button', { name: 'Add Country in list' });
    await within(palette).findByRole('button', { name: 'Add Applicant is an adult' });
    return { requests, palette, user: userEvent.setup() };
}

const nodes = () => [...document.querySelectorAll<HTMLElement>('.react-flow__node')];
const button = (name: string) => screen.getByRole('button', { name });

beforeEach(stubCanvas);

describe('editor palette', () => {
    it('offers the gates, and the conditions and locked C# rules of the schema', async () => {
        const { palette, requests } = await open();
        for (const name of ['AND', 'OR', 'XOR', 'NOT']) {
            const item = within(palette).getByRole('button', { name: `Add ${name} gate` });
            expect(item).toHaveAttribute('draggable', 'true');
        }
        const list = requests.find((r) => new URL(r.url).pathname === '/api/v1/conditions');
        expect(new URL(list?.url ?? '').searchParams.get('contextSchema')).toBe('loan-application');
        expect(within(palette).queryByText('Order is big')).not.toBeInTheDocument();
        expect(within(palette).getAllByRole('img', { name: /locked/i })).toHaveLength(3);
    });

    it('searches by name and id', async () => {
        const { palette, user } = await open();
        const search = within(palette).getByRole('searchbox', { name: 'Search the palette' });
        await user.type(search, 'country-in');
        expect(within(palette).getAllByRole('button')).toHaveLength(1);
        await user.clear(search);
        await user.type(search, 'zzz');
        expect(within(palette).queryByRole('button')).not.toBeInTheDocument();
        expect(within(palette).getByText('Nothing matches the search.')).toBeInTheDocument();
    });

    it('adds the focused item with Enter, selects it and marks the changes unsaved', async () => {
        const { user } = await open();
        expect(nodes()).toHaveLength(1);
        expect(screen.queryByText('Unsaved changes')).not.toBeInTheDocument();
        button('Add Applicant is an adult').focus();
        await user.keyboard('{Enter}');
        expect(nodes()).toHaveLength(2);
        expect(screen.getByText('applicant.age >= 18')).toBeInTheDocument();
        expect(nodes()[1]).toHaveClass('selected');
        expect(screen.getByText('Unsaved changes')).toBeInTheDocument();
    });

    it('adds what is dropped on the canvas, and nothing else', async () => {
        await open();
        const canvas = screen.getByTestId('canvas');
        const drop = (type: string, value: string) =>
            fireEvent.drop(canvas, {
                dataTransfer: {
                    types: [type],
                    getData: (wanted: string) => (wanted === type ? value : ''),
                },
            });
        drop('text/plain', 'gate:and');
        drop(dragType, 'gate:nand');
        expect(nodes()).toHaveLength(1);
        drop(dragType, 'gate:and');
        expect(nodes()).toHaveLength(2);
    });
});

describe('editor shortcuts and toolbar', () => {
    it('undoes, redoes, copies, pastes and deletes', async () => {
        const { user } = await open();
        expect(button('Undo')).toBeDisabled();
        await user.click(button('Add AND gate'));
        await user.keyboard('{Control>}z{/Control}');
        expect(nodes()).toHaveLength(1);
        await user.keyboard('{Control>}y{/Control}');
        expect(nodes()).toHaveLength(2);
        await user.click(button('Add OR gate'));
        await user.keyboard('{Control>}c{/Control}{Control>}v{/Control}');
        expect(nodes()).toHaveLength(4);
        await user.keyboard('{Delete}');
        expect(nodes()).toHaveLength(3);
        await user.click(button('Undo'));
        expect(nodes()).toHaveLength(4);
        await user.click(button('Redo'));
        expect(nodes()).toHaveLength(3);
    });

    it('leaves the keys of a text box alone', async () => {
        const { user, palette } = await open();
        await user.click(button('Add AND gate'));
        await user.click(within(palette).getByRole('searchbox'));
        await user.keyboard('ab{Backspace}{Delete}{Control>}z{/Control}{Control>}v{/Control}');
        expect(nodes()).toHaveLength(2);
    });

    it('never deletes the decision', async () => {
        const { user } = await open();
        const [decision] = nodes() as [HTMLElement];
        fireEvent.click(decision);
        await waitFor(() => {
            expect(decision).toHaveClass('selected');
        });
        await user.keyboard('{Delete}');
        expect(nodes()).toHaveLength(1);
    });

    it('lays the nodes out as one step to undo', async () => {
        const { user } = await open();
        await user.click(button('Add AND gate'));
        const places = () => nodes().map((node) => node.style.transform);
        const before = places();
        await user.click(button('Auto layout'));
        expect(places()).not.toEqual(before);
        await user.click(button('Undo'));
        expect(places()).toEqual(before);
    });
});

describe('without the right to edit', () => {
    it.each([
        ['a Viewer', { ...editor, canEdit: false }, false],
        ['an archived rule set', editor, true],
    ])('shows %s no palette and no editor actions', async (_, user, archived) => {
        serve(user, archived);
        renderApp('/rule-sets/loan');
        expect(await screen.findByText('Formula')).toBeInTheDocument();
        await waitFor(() => {
            expect(nodes()).toHaveLength(1);
        });
        expect(screen.queryByRole('complementary', { name: 'Palette' })).not.toBeInTheDocument();
        const actions = screen.queryByRole('button', { name: /^(Add|Undo|Redo|Auto)/ });
        expect(actions).not.toBeInTheDocument();
    });
});
