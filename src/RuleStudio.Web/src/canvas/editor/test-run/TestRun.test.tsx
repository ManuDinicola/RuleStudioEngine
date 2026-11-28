import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it } from 'vitest';
import type { Graph } from '@/canvas/types';
import { renderApp } from '@/test/app';
import { stubCanvas } from '@/test/canvas';
import { serveEditor } from '@/test/editor';
import { gate, graph, rule } from '@/test/graph';
import { json } from '@/test/server';
import { editor } from '@/test/studio';

const runPath = '/api/v1/rule-sets/loan/draft/test-run';
const casesPath = '/api/v1/rule-sets/loan/test-cases';

const jsonSchema = {
    type: 'object',
    properties: {
        age: { type: 'integer' },
        country: { type: 'string', examples: ['BE'] },
    },
    required: ['age', 'country'],
};

const draft = graph(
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

const outcome = {
    decision: false,
    durationMs: 1.5,
    nodes: [
        { nodeId: 'decision', result: 'NotSatisfied' },
        { nodeId: 'n-and', result: 'NotSatisfied' },
        { nodeId: 'n-a', result: 'NotSatisfied', reason: 'No guarantor.' },
        { nodeId: 'n-b', result: 'Skipped' },
    ],
};

async function open(answer: (path: string) => Response | undefined = () => undefined) {
    const requests = serveEditor(editor, false, draft, (request, path) => {
        if (path === '/api/v1/catalog/context-schemas') {
            return json(200, [{ id: 'loan-application', name: 'Loan', jsonSchema }]);
        }
        const own = answer(path);
        if (own) {
            return own;
        }
        if (path === runPath) {
            return json(200, outcome);
        }
        return path === casesPath && request.method === 'POST' ? json(201, {}) : undefined;
    });
    renderApp('/rule-sets/loan');
    const user = userEvent.setup();
    await user.click(await screen.findByRole('tab', { name: 'Test run' }));
    const context = await screen.findByRole<HTMLTextAreaElement>('textbox', {
        name: 'Test context (JSON)',
    });
    await waitFor(() => {
        expect(context.value).not.toBe('');
    });
    const body = async (path: string) => {
        const sent = requests.find((r) => r.method === 'POST' && new URL(r.url).pathname === path);
        return sent ? await sent.clone().text() : undefined;
    };
    return { user, context, body };
}

const node = (id: string) =>
    document.querySelector<HTMLElement>(`.react-flow__node[data-id="${id}"]`) ?? document.body;
const result = (id: string) => node(id).querySelector<HTMLElement>('[data-result]')?.dataset.result;
const type = (box: HTMLElement, value: string) => fireEvent.change(box, { target: { value } });
const press = (name: string) => screen.getByRole('button', { name });

beforeEach(stubCanvas);

describe('test run', () => {
    it('starts with an example of the context schema, and asks for fictitious data', async () => {
        const { context } = await open();
        expect(JSON.parse(context.value)).toEqual({ age: 0, country: 'BE' });
        expect(JSON.parse(context.dataset.schema ?? '')).toEqual(jsonSchema);
        expect(screen.getByText('Use fictitious data only.')).toBeInTheDocument();
    });

    it('sends the canvas and the context as typed, and shows the outcome on the canvas', async () => {
        const { user, context, body } = await open();
        type(context, '{ "age": 12345678901234567890, "country": "FR" }');
        await user.click(press('Run'));

        expect(await screen.findByText('Decision: FALSE')).toBeInTheDocument();
        const sent = (await body(runPath)) ?? '';
        expect(sent).toContain('"context":{ "age": 12345678901234567890, "country": "FR" }');
        expect((JSON.parse(sent) as { graph: Graph }).graph.edges).toEqual(draft.edges);
        expect(result('n-a')).toBe('NotSatisfied');
        expect(result('n-b')).toBe('Skipped');
        const card = within(node('n-a'));
        expect(card.getByText('Not satisfied')).toBeInTheDocument();
        expect(card.getByRole('tooltip', { hidden: true })).toHaveTextContent('No guarantor.');
        expect(node('n-a')).toHaveAccessibleName(/Not satisfied: No guarantor\./);
        expect(within(node('decision')).getByText('FALSE')).toBeInTheDocument();
        // Nothing of the context is kept in the browser.
        expect(window.localStorage).toHaveLength(0);
        expect(window.sessionStorage).toHaveLength(0);
    });

    it('removes the overlay when the graph changes', async () => {
        const { user } = await open();
        await user.click(press('Run'));
        await waitFor(() => {
            expect(result('n-a')).toBe('NotSatisfied');
        });

        fireEvent.click(node('n-b'));
        await user.click(await screen.findByRole('button', { name: 'Delete' }));

        expect(result('n-a')).toBeUndefined();
        expect(screen.queryByText('Decision: FALSE')).not.toBeInTheDocument();
    });

    it('does not send a text that is not a JSON object', async () => {
        const { user, context, body } = await open();
        type(context, '[1]');
        await user.click(press('Run'));
        expect(screen.getByRole('alert')).toHaveTextContent('must be a JSON object');
        type(context, '{');
        expect(screen.getByRole('alert')).toHaveTextContent('not valid JSON');
        expect(await body(runPath)).toBeUndefined();
    });

    it('lists what the host says is wrong with the context', async () => {
        const { user } = await open((path) =>
            path === runPath
                ? json(400, {
                      type: 'context-invalid',
                      title: 'The context is invalid.',
                      errors: [{ field: 'age', message: 'Must be a number.' }],
                  })
                : undefined,
        );
        await user.click(press('Run'));
        expect(await screen.findByText('age: Must be a number.')).toBeInTheDocument();
        expect(screen.getByText('The test run failed.')).toBeInTheDocument();
    });

    it('shows the node of a rule that failed', async () => {
        const { user } = await open((path) =>
            path === runPath
                ? json(200, {
                      decision: null,
                      durationMs: null,
                      nodes: [{ nodeId: 'n-a', result: 'Error', reason: 'It broke.' }],
                  })
                : undefined,
        );
        await user.click(press('Run'));
        expect(await screen.findByText('No decision: a rule failed.')).toBeInTheDocument();
        expect(result('n-a')).toBe('Error');
        expect(result('decision')).toBeUndefined();
    });

    it('saves the context with the expected decision as a test case', async () => {
        const { user, body } = await open();
        await user.click(press('Run'));
        await screen.findByText('Decision: FALSE');
        await user.click(press('Save as test case'));
        const dialog = within(screen.getByRole('dialog'));
        const expected = dialog.getByRole('combobox', { name: 'Expected decision' });
        // What the run of this context decided.
        expect(expected).toHaveValue('false');
        await user.type(dialog.getByRole('textbox', { name: 'Name' }), '  Minor ');
        await user.selectOptions(expected, 'true');
        await user.click(dialog.getByRole('button', { name: 'Save test case' }));

        await waitFor(() => {
            expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
        });
        expect(JSON.parse((await body(casesPath)) ?? '')).toEqual({
            name: 'Minor',
            expectedDecision: true,
            context: { age: 0, country: 'BE' },
        });
        expect(screen.getByText('Test case “Minor” saved.')).toBeInTheDocument();
    });

    it('asks for the decision when the context was not run, and shows why saving failed', async () => {
        const { user } = await open((path) =>
            path === casesPath
                ? json(409, { type: 'conflict', title: 'The name is taken.' })
                : undefined,
        );
        await user.click(press('Save as test case'));
        const dialog = within(screen.getByRole('dialog'));
        const save = dialog.getByRole('button', { name: 'Save test case' });
        await user.type(dialog.getByRole('textbox', { name: 'Name' }), 'Minor');
        expect(save).toBeDisabled();
        await user.selectOptions(
            dialog.getByRole('combobox', { name: 'Expected decision' }),
            'true',
        );
        await user.click(save);
        expect(await dialog.findByText('The name is taken.')).toBeInTheDocument();
    });
});
