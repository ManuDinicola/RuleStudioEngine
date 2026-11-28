import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it } from 'vitest';
import { renderApp } from '@/test/app';
import { stubCanvas } from '@/test/canvas';
import { serveEditor as serve } from '@/test/editor';
import { editor } from '@/test/studio';
import { dragType } from './palette-items';

async function open() {
    const requests = serve();
    renderApp('/rule-sets/loan');
    const palette = await screen.findByRole('complementary', { name: 'Palette' });
    await within(palette).findByRole('button', { name: 'Add Country in list' });
    await within(palette).findByRole('button', { name: 'Add Applicant is an adult v2' });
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
        button('Add Applicant is an adult v2').focus();
        await user.keyboard('{Enter}');
        expect(nodes()).toHaveLength(2);
        expect(nodes()[1]).toHaveTextContent('applicant.age >= 18');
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
        expect(await screen.findByRole('region', { name: 'Formula' })).toBeInTheDocument();
        await waitFor(() => {
            expect(nodes()).toHaveLength(1);
        });
        expect(screen.queryByRole('complementary', { name: 'Palette' })).not.toBeInTheDocument();
        const actions = screen.queryByRole('button', { name: /^(Add|Undo|Redo|Auto)/ });
        expect(actions).not.toBeInTheDocument();
    });
});

describe('what a screen reader hears in the palette', () => {
    it('says that a C# rule is locked, and that one is deprecated', async () => {
        stubCanvas();
        serve();
        renderApp('/rule-sets/loan');
        const palette = await screen.findByRole('complementary', { name: 'Palette' });
        const deprecated = await within(palette).findByRole('button', {
            name: 'Add Has guarantor',
        });
        expect(deprecated).toHaveAccessibleDescription(/Deprecated Logic locked/);
        const locked = within(palette).getByRole('button', { name: 'Add Is blacklisted' });
        expect(locked).toHaveAccessibleDescription(/Logic locked/);
        expect(locked).not.toHaveAccessibleDescription(/Deprecated/);
        expect(
            within(palette).getByRole('button', { name: 'Add AND gate' }),
        ).not.toHaveAccessibleDescription(/Logic locked|Deprecated/);
    });
});
