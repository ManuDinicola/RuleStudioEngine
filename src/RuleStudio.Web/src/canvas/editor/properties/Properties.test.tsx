import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { beforeEach, describe, expect, it } from 'vitest';
import type { Graph } from '@/canvas/types';
import { renderApp } from '@/test/app';
import { stubCanvas } from '@/test/canvas';
import { serveEditor } from '@/test/editor';
import { codeRules, condition, gate, graph, rule } from '@/test/graph';
import { editor } from '@/test/studio';

async function open(draft?: Graph) {
    serveEditor(editor, false, draft);
    renderApp('/rule-sets/loan');
    const palette = await screen.findByRole('complementary', { name: 'Palette' });
    await within(palette).findByRole('button', { name: 'Add Country in list' });
    await within(palette).findByRole('button', { name: 'Add Applicant is an adult v2' });
    return userEvent.setup();
}

const panel = () => screen.getByRole('complementary', { name: 'Properties' });
const inPanel = () => within(panel());
const node = (id: string) => {
    const found = document.querySelector<HTMLElement>(`.react-flow__node[data-id="${id}"]`);
    if (!found) {
        throw new Error(`No node ${id}`);
    }
    return found;
};
const addedNode = () =>
    [...document.querySelectorAll<HTMLElement>('.react-flow__node')].at(-1)?.dataset.id ?? '';
const button = (name: string) => () => screen.getByRole('button', { name });

/** Presses Tab until the element has the focus: what a keyboard user can do. */
async function tabTo(user: UserEvent, element: () => HTMLElement) {
    for (let presses = 0; presses < 200; presses++) {
        if (document.activeElement === element()) {
            return;
        }
        await user.tab();
    }
    throw new Error('Tab does not reach the element.');
}

async function press(user: UserEvent, element: () => HTMLElement) {
    await tabTo(user, element);
    await user.keyboard('{Enter}');
}

async function openNode(user: UserEvent, id: string) {
    await press(user, () => node(id));
    await waitFor(() => {
        expect(panel()).toHaveFocus();
    });
}

/**
 * Chooses in a list that has the focus. jsdom does not move through a select with the arrow keys; a browser does, and
 * fires the change this fires.
 */
async function choose(user: UserEvent, name: string, option: string) {
    const list = () => inPanel().getByRole('combobox', { name });
    await tabTo(user, list);
    const found = within(list()).getByRole<HTMLOptionElement>('option', { name: option });
    fireEvent.change(list(), { target: { value: found.value } });
}

const options = (name: string) =>
    within(inPanel().getByRole('combobox', { name }))
        .getAllByRole('option')
        .map((option) => option.textContent);

const inputRows = () =>
    within(inPanel().getByRole('list', { name: 'Inputs (run order)' })).getAllByRole('listitem');
const inputs = () =>
    inputRows().map((item) => item.querySelector('[data-input-name]')?.textContent);

beforeEach(stubCanvas);

describe('keyboard operation', () => {
    it('adds a gate, connects and reorders with the keyboard only', async () => {
        const user = await open();
        const add = async (name: string) => {
            await press(user, button(`Add ${name}`));
            return addedNode();
        };
        const and = await add('AND gate');
        const country = await add('Country in list');
        const adult = await add('Applicant is an adult v2');

        await openNode(user, and);
        await choose(user, 'Output connects to', 'Decision');
        await openNode(user, country);
        // The decision has its one input.
        expect(options('Output connects to')).toEqual(['Not connected', 'AND']);
        await choose(user, 'Output connects to', 'AND');
        await openNode(user, adult);
        await choose(user, 'Output connects to', 'AND');

        await openNode(user, and);
        expect(inputs()).toEqual(['Country in list', 'Applicant is an adult']);
        const up = () => inPanel().getByRole('button', { name: 'Move Applicant is an adult up' });
        await press(user, up);
        expect(inputs()).toEqual(['Applicant is an adult', 'Country in list']);
        expect(up()).toHaveFocus();
        expect(up()).toHaveAttribute('aria-disabled', 'true');
        await press(user, () =>
            inPanel().getByRole('button', { name: 'Move Applicant is an adult down' }),
        );
        expect(inputs()).toEqual(['Country in list', 'Applicant is an adult']);
    }, 20_000);

    it('numbers nodes that would have the same name', async () => {
        const user = await open(
            graph([gate('n-a', 'or'), gate('n-b', 'or'), rule('n-g', 'loan.has-guarantor')]),
        );
        await openNode(user, 'n-g');
        expect(options('Output connects to')).toEqual([
            'Not connected',
            'Decision',
            'OR 1',
            'OR 2',
        ]);
        expect(node('n-b')).toHaveAccessibleName('OR 2');
    });
});

describe('properties panel', () => {
    it('says what to do while nothing is selected', async () => {
        await open();
        expect(inPanel().getByText(/Select one node/)).toBeInTheDocument();
    });

    it('shows a code rule, and its parameters update the graph', async () => {
        const user = await open(graph([rule('n-country', 'applicant.country-in')]));
        await openNode(user, 'n-country');
        expect(inPanel().getByRole('heading', { name: 'Country in list' })).toBeInTheDocument();
        expect(inPanel().getByText('applicant.country-in')).toBeInTheDocument();
        expect(inPanel().getByText('Country in list.')).toBeInTheDocument();
        expect(inPanel().getByText('loan-application')).toBeInTheDocument();
        expect(
            inPanel().getByText('Logic is defined in C# and cannot be edited here.'),
        ).toBeInTheDocument();
        expect(inPanel().queryByText(/deprecated/i)).not.toBeInTheDocument();

        // Opening the form changes nothing.
        expect(screen.queryByText('Unsaved changes')).not.toBeInTheDocument();

        const box = () => inPanel().getByRole('textbox', { name: /countries/ });
        await tabTo(user, box);
        await user.keyboard('BE{Enter}LU{Enter}');
        expect(node('n-country')).toHaveTextContent('countries: BE, LU');
        expect(box()).toHaveFocus();
        await press(user, button('Remove BE'));
        expect(node('n-country')).toHaveTextContent('countries: LU');
        // Undo changes the form too.
        await press(user, button('Undo'));
        expect(node('n-country')).toHaveTextContent('countries: BE, LU');
        expect(inPanel().getByRole('button', { name: 'Remove BE' })).toBeInTheDocument();
        expect(button('Redo')()).toBeEnabled();
    });

    it('leaves Delete and Backspace to the controls of a parameter form', async () => {
        codeRules[0].parameterSchema = {
            type: 'object',
            properties: {
                strict: { type: 'boolean' },
                mode: { type: 'string', enum: ['Strict', 'Lenient'] },
            },
        };
        try {
            const user = await open(graph([rule('n-flag', 'applicant.country-in')]));
            await openNode(user, 'n-flag');
            await tabTo(user, () => inPanel().getByRole('checkbox', { name: /strict/ }));
            await user.keyboard(' ');
            expect(node('n-flag')).toHaveTextContent('strict: true');
            await user.keyboard('{Backspace}{Delete}');
            expect(node('n-flag')).toBeInTheDocument();

            // A list of choices is the browser's own, with the name of the parameter.
            await choose(user, 'mode', 'Lenient');
            expect(node('n-flag')).toHaveTextContent('mode: Lenient');
        } finally {
            codeRules[0].parameterSchema = countrySchema;
        }
    });

    it('keeps typing in one field as one step to undo', async () => {
        codeRules[0].parameterSchema = {
            type: 'object',
            properties: { minimum: { type: 'integer' } },
            required: ['minimum'],
        };
        try {
            const user = await open(graph([rule('n-min', 'applicant.country-in')]));
            await openNode(user, 'n-min');
            await tabTo(user, () => inPanel().getByRole('spinbutton', { name: /minimum/ }));
            await user.keyboard('250');
            expect(node('n-min')).toHaveTextContent('minimum: 250');
            await press(user, button('Undo'));
            expect(node('n-min')).not.toHaveTextContent('minimum');
            expect(button('Undo')()).toBeDisabled();
            expect(button('Redo')()).toBeEnabled();
        } finally {
            codeRules[0].parameterSchema = countrySchema;
        }
    });

    it('warns about a deprecated rule', async () => {
        const user = await open(graph([rule('n-g', 'loan.has-guarantor')]));
        await openNode(user, 'n-g');
        expect(inPanel().getByText(/This rule is deprecated/)).toBeInTheDocument();
        expect(inPanel().getByText('This rule has no parameters.')).toBeInTheDocument();
    });

    it('shows a condition and its clauses', async () => {
        const user = await open(graph([condition('n-a', 'applicant.is-adult', 2)]));
        await openNode(user, 'n-a');
        expect(
            inPanel().getByRole('heading', { name: 'Applicant is an adult' }),
        ).toBeInTheDocument();
        expect(inPanel().getByText('v2')).toBeInTheDocument();
        expect(inPanel().getByText('applicant.age >= 18')).toBeInTheDocument();
    });

    it('switches the operator, keeps the inputs, and deletes the node', async () => {
        const user = await open(
            graph([gate('n-g', 'and'), gate('n-n', 'not')], [['n-n', 'n-g', 10]]),
        );
        await openNode(user, 'n-g');
        expect(options('Operator')).toEqual(['AND', 'OR', 'XOR']);
        await choose(user, 'Operator', 'XOR');
        expect(node('n-g')).toHaveTextContent('XOR');
        expect(inputs()).toEqual(['NOT']);
        await press(user, () => inPanel().getByRole('button', { name: 'Delete' }));
        expect(document.querySelector('[data-id="n-g"]')).toBeNull();
        expect(panel()).toHaveFocus();
        await openNode(user, 'n-n');
        expect(inPanel().queryByRole('combobox', { name: 'Operator' })).not.toBeInTheDocument();
    });

    it('offers nothing to edit on the decision', async () => {
        const user = await open();
        await openNode(user, 'decision');
        expect(inPanel().queryByRole('button')).not.toBeInTheDocument();
        expect(inPanel().queryByRole('combobox')).not.toBeInTheDocument();
    });

    it('reorders inputs by dragging them', async () => {
        const user = await open(
            graph(
                [gate('n-g', 'or'), gate('n-n', 'not'), gate('n-x', 'xor')],
                [
                    ['n-n', 'n-g', 10],
                    ['n-x', 'n-g', 20],
                ],
            ),
        );
        await openNode(user, 'n-g');
        const [first, second] = inputRows();
        if (!first || !second) {
            throw new Error('Two inputs are expected.');
        }
        const data = new Map<string, string>();
        const dataTransfer = {
            get types() {
                return [...data.keys()];
            },
            setData: (type: string, value: string) => data.set(type, value),
            getData: (type: string) => data.get(type) ?? '',
        };
        fireEvent.dragStart(second, { dataTransfer });
        fireEvent.dragOver(first, { dataTransfer });
        fireEvent.drop(first, { dataTransfer });
        expect(inputs()).toEqual(['XOR', 'NOT']);
    });
});

const countrySchema = codeRules[0].parameterSchema;
