// The storyline of the demo video, one step per segment of narration.json. All data is fictitious. It uses fixed ids,
// so it needs a new stack. Each step lasts at least as long as its narration, when voice.py has run.
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import type { Locator } from '@playwright/test';
import { urls } from '../helpers/env.mjs';
import { expect, Guard, roles, signIn, test } from '../helpers/fixtures.ts';
import { specContext } from '../helpers/graphs.ts';
import { engineServes, evaluate } from '../helpers/stack.ts';
import {
    centre,
    dialog,
    input,
    node,
    nodeNamed,
    output,
    paste,
    tab,
    viewSettled,
} from '../helpers/ui.ts';
import { Recorder, showPointer } from './recorder.ts';
import { work } from './work.mjs';

interface Segment {
    id: string;
    caption: string;
    speech: string;
}

const segments = JSON.parse(
    readFileSync(new URL('./narration.json', import.meta.url), 'utf8'),
) as Segment[];
const lengthsFile = join(work, 'audio', 'durations.json');
const lengths = existsSync(lengthsFile)
    ? (JSON.parse(readFileSync(lengthsFile, 'utf8')) as Record<string, number>)
    : undefined;

/** Without a voice: about the time the same words would take. */
const secondsOf = (segment: Segment) =>
    lengths?.[segment.id] ?? segment.speech.split(' ').length / 2.6;

const ruleSet = 'loan-eligibility';
const applicant = {
    applicant: { age: 34, countryCode: 'NL', isBlacklisted: false },
    amount: 25000,
    hasGuarantor: false,
};

test('The walkthrough of the demo video.', async ({ browser, request }) => {
    // A window of its own: 1600x820 at scale 1.2 gives 1920x984, which leaves room for the captions below.
    const context = await browser.newContext({
        baseURL: urls.studio,
        viewport: { width: 1600, height: 820 },
        deviceScaleFactor: 1.2,
    });
    const guard = new Guard();
    await guard.watch(context);
    await showPointer(context);
    await signIn(context, 'demo.publisher', roles.publisher, urls.studio);
    const page = await context.newPage();
    await page.goto('/');
    await expect(page.getByRole('button', { name: 'New rule set' }).first()).toBeVisible();

    const recorder = new Recorder(page, join(work, 'frames'));
    const timeline: { id: string; start: number; end: number }[] = [];
    const pause = (ms: number) => page.waitForTimeout(ms);

    async function step(
        id: string,
        actions: (until: (share: number) => Promise<void>) => Promise<void>,
    ): Promise<void> {
        const segment = segments.find((known) => known.id === id)!;
        const start = recorder.now();
        const length = secondsOf(segment) * 1000;
        /** Waits until this share of the narration has been spoken, so that the screen does not run ahead. */
        const until = (share: number) =>
            pause(Math.max(0, start + length * share - recorder.now()));
        await actions(until);
        await pause(Math.max(900, start + length + 900 - recorder.now()));
        timeline.push({ id, start, end: recorder.now() });
    }

    let pointer = { x: 800, y: 400 };
    async function glideTo(x: number, y: number, ms = 450) {
        const from = pointer;
        const count = Math.max(6, Math.round(ms / 50));
        for (let i = 1; i <= count; i++) {
            const t = i / count;
            const eased = t * t * (3 - 2 * t);
            await page.mouse.move(from.x + (x - from.x) * eased, from.y + (y - from.y) * eased);
            await pause(15);
        }
        pointer = { x, y };
    }
    async function glide(to: Locator) {
        await to.scrollIntoViewIfNeeded();
        const at = await centre(to);
        await glideTo(at.x, at.y);
    }
    async function click(target: Locator) {
        await glide(target);
        await pause(150);
        await target.click();
        await pause(300);
    }
    async function type(target: Locator, text: string) {
        await click(target);
        await target.fill('');
        await target.pressSequentially(text, { delay: 25 });
        await pause(150);
    }
    async function choose(target: Locator, value: string) {
        await glide(target);
        await pause(250);
        await target.selectOption(value);
        await pause(300);
    }
    const link = (name: string) => page.getByRole('link', { name, exact: true }).first();
    const button = (name: string | RegExp) => page.getByRole('button', { name, exact: true });

    /** The engine's real answer, shown over the page: the engine has no screen of its own. */
    async function callEngine(version: number, decision: boolean) {
        await engineServes(request, ruleSet, version, applicant);
        const answer = await evaluate(request, ruleSet, applicant);
        const body = (await answer.json()) as Record<string, unknown>;
        expect(body).toMatchObject({ ruleSetVersion: version, decision });
        const sent = [
            '{',
            `  "ruleSetId": "${ruleSet}",`,
            '  "context": {',
            '    "applicant": { "age": 34, "countryCode": "NL", "isBlacklisted": false },',
            '    "amount": 25000,',
            '    "hasGuarantor": false',
            '  }',
            '}',
        ].join('\n');
        // Three members of the real answer; the rest is left out, and marked so.
        const received = [
            '{',
            ...['ruleSetId', 'ruleSetVersion', 'decision'].map(
                (key) => `  "${key}": ${JSON.stringify(body[key])},`,
            ),
            '  ...',
            '}',
        ].join('\n');
        await page.evaluate(
            ([sentText, status, receivedText]) => {
                const make = (
                    tag: string,
                    text: string,
                    styles: Partial<CSSStyleDeclaration>,
                ) => {
                    const element = document.createElement(tag);
                    element.textContent = text;
                    Object.assign(element.style, { margin: '0', ...styles });
                    return element;
                };
                const shade = make('div', '', {
                    position: 'fixed',
                    inset: '0',
                    background: 'rgba(15, 23, 42, 0.65)',
                    zIndex: '2147483000',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                });
                shade.id = 'demo-engine';
                const panel = make('div', '', {
                    background: '#0f172a',
                    color: '#e2e8f0',
                    borderRadius: '12px',
                    padding: '28px 36px',
                    width: '900px',
                });
                const code = { whiteSpace: 'pre', fontFamily: 'Consolas, monospace' };
                panel.append(
                    make('p', 'Call to the rules engine', { color: '#94a3b8', fontSize: '20px' }),
                    make('p', 'POST /api/v1/evaluations', {
                        ...code,
                        color: '#fbbf24',
                        fontSize: '22px',
                        margin: '8px 0',
                    }),
                    make('pre', sentText!, { ...code, fontSize: '19px' }),
                    make('p', status!, {
                        ...code,
                        color: '#4ade80',
                        fontSize: '22px',
                        margin: '16px 0 8px',
                    }),
                    make('pre', receivedText!, { ...code, color: 'white', fontSize: '26px' }),
                );
                shade.append(panel);
                document.body.append(shade);
            },
            [sent, `${String(answer.status())} OK`, received],
        );
    }
    const closeEngine = () =>
        page.evaluate(() => {
            document.getElementById('demo-engine')?.remove();
        });

    async function publish(comment: string, version: number) {
        await click(page.getByRole('toolbar').getByRole('button', { name: 'Publish' }));
        const box = dialog(page, 'Publish this draft');
        await type(box.getByLabel('Comment'), comment);
        await click(box.getByRole('button', { name: /^(Save and publish|Publish)$/ }));
        await expect(page.getByText(`Published as v${String(version)}.`)).toBeVisible();
        await pause(1800);
        await click(box.getByRole('button', { name: 'Close' }).last());
        await expect(box).toBeHidden();
    }

    async function openFromList() {
        await click(link('Rule sets'));
        await click(link('Loan eligibility'));
        await expect(node(page, 'decision')).toBeVisible();
    }

    const countryCard = () => page.locator('.react-flow__node', { hasText: 'Country in list' });

    recorder.start();

    await step('intro', async (until) => {
        await until(0.45);
        for (const name of ['Rule sets', 'Conditions', 'C# rules', 'Audit log']) {
            await glide(link(name));
        }
    });

    await step('create', async (until) => {
        await until(0.2);
        await click(button('New rule set').first());
        const box = dialog(page, 'New rule set');
        await type(box.getByLabel('Name', { exact: true }), 'Loan eligibility');
        await type(box.getByLabel('Id', { exact: true }), ruleSet);
        await type(box.getByLabel('Description (optional)'), 'Made-up rules for this demo');
        await choose(box.getByLabel('Context schema'), 'loan-application');
        await until(0.9);
        await click(box.getByRole('button', { name: 'Create' }));
        await expect(node(page, 'decision')).toBeVisible();
    });

    await step('condition', async (until) => {
        await click(link('Conditions'));
        await click(button('New condition').first());
        const box = dialog(page, 'New condition');
        await type(box.getByLabel('Name', { exact: true }), 'Applicant is an adult');
        await type(box.getByLabel('Id', { exact: true }), 'applicant.is-adult');
        await choose(box.getByLabel('Context schema'), 'loan-application');
        await until(0.45);
        await choose(box.getByLabel('Field of clause 1'), 'applicant.age');
        // A headless browser draws no drop-down: the list is opened in place for a moment.
        const operators = box.getByLabel('Operator of clause 1');
        await glide(operators);
        await operators.evaluate((element: HTMLSelectElement) => {
            element.size = element.options.length;
            element.style.height = 'auto';
        });
        await operators.scrollIntoViewIfNeeded();
        await until(0.8);
        await operators.evaluate((element: HTMLSelectElement) => {
            element.size = 0;
            element.style.height = '';
        });
        await choose(operators, 'gte');
        await type(box.getByLabel('Value of clause 1'), '18');
        await until(1);
        await click(box.getByRole('button', { name: 'Save', exact: true }));
        await expect(box).toBeHidden();
        await expect(page.getByRole('table')).toContainText('applicant.is-adult');
    });

    await step('drag', async (until) => {
        await openFromList();
        await until(0.3);
        const size = (await page.getByTestId('canvas').boundingBox())!;
        const places = [
            ['Applicant is an adult', 0.16, 0.13],
            ['Country in list', 0.16, 0.37],
            ['Has guarantor', 0.16, 0.61],
            ['Is blacklisted', 0.16, 0.85],
            ['OR gate', 0.5, 0.17],
            ['NOT gate', 0.5, 0.85],
            ['AND gate', 0.82, 0.17],
        ] as const;
        for (const [item, x, y] of places) {
            await glide(page.getByRole('button', { name: `Add ${item}` }));
            await page.mouse.down();
            await glideTo(size.x + size.width * x, size.y + size.height * y, 500);
            await page.mouse.up();
            await pause(200);
        }
        await expect(page.locator('.react-flow__node')).toHaveCount(8);
    });

    async function line(from: Locator, to: Locator) {
        await glide(output(from));
        await page.mouse.down();
        const end = await centre(input(to));
        await glideTo(end.x, end.y, 500);
        await page.mouse.up();
        await pause(250);
    }
    async function autoLayout() {
        await click(button('Auto layout'));
        await viewSettled(page);
    }
    await step('connect', async (until) => {
        await autoLayout();
        await until(0.25);
        const and = nodeNamed(page, 'AND');
        const or = nodeNamed(page, 'OR');
        const not = nodeNamed(page, 'NOT');
        await line(nodeNamed(page, 'Applicant is an adult'), and);
        await line(nodeNamed(page, 'Country in list'), or);
        await line(nodeNamed(page, 'Has guarantor'), or);
        await until(0.55);
        await line(nodeNamed(page, 'Is blacklisted'), not);
        await line(or, and);
        await line(not, and);
        await line(and, node(page, 'decision'));
        await expect(page.locator('.react-flow__edge')).toHaveCount(7);
        await autoLayout();
    });

    await step('problem', async (until) => {
        await click(tab(page, /^Problems/));
        await until(0.35);
        await click(countryCard());
        const countries = page
            .getByRole('complementary', { name: 'Properties' })
            .getByRole('textbox');
        for (const code of ['BE', 'LU', 'NL']) {
            await type(countries, code);
            await countries.press('Enter');
            await pause(300);
        }
        // What is left is the warning that there is no test case yet.
        await expect(tab(page, 'Problems (1)')).toBeVisible();
        await glide(tab(page, /^Problems/));
    });

    await step('formula', async (until) => {
        await click(tab(page, /^Formula/));
        await expect(page.getByText(/country-in\(BE, LU, NL\)/).last()).toBeVisible();
        await until(0.7);
        await click(button('Save'));
        await expect(page.getByText('Draft saved.')).toBeAttached();
    });

    await step('testrun', async (until) => {
        await click(tab(page, 'Test run'));
        await until(0.15);
        await paste(page, page, 'Test context (JSON)', JSON.stringify(specContext, null, 2));
        await pause(1200);
        await click(button('Run'));
        await expect(page.getByRole('region', { name: 'Test run result' })).toContainText(
            'Decision: TRUE',
        );
        await pause(1500);
        await page.evaluate(() => {
            window.scrollTo({ top: 0, behavior: 'smooth' });
        });
        await until(0.55);
        await glide(countryCard());
        await expect(countryCard().getByRole('tooltip')).toBeVisible();
        await until(1);
    });

    await step('testcase', async (until) => {
        await click(button('Save as test case'));
        const box = dialog(page, 'Save as test case');
        await type(box.getByLabel('Name'), 'Adult with a guarantor');
        await until(0.4);
        await click(box.getByRole('button', { name: 'Save test case' }));
        await expect(box).toBeHidden();
        await click(tab(page, /^Test cases \(1\)/));
        await click(button('Run all'));
        await expect(page.getByText('1 passed, 0 failed')).toBeVisible();
    });

    await step('publish', async (until) => {
        await until(0.2);
        await publish('First version', 1);
    });

    await step('engine', async (until) => {
        await until(0.2);
        await callEngine(1, true);
        await until(1);
        await pause(2500);
    });
    await closeEngine();

    await step('change', async (until) => {
        await click(tab(page, /^Formula/));
        await click(countryCard());
        await until(0.45);
        await click(button('Remove NL'));
        await until(0.75);
        await publish('The Netherlands are no longer accepted', 2);
    });

    await step('engine2', async (until) => {
        await callEngine(2, false);
        await until(1);
        await pause(1500);
    });
    await closeEngine();

    await step('compare', async (until) => {
        await click(link('Version history'));
        await until(0.25);
        await click(button('Compare v1'));
        await expect(dialog(page, 'Compare v1').getByRole('combobox')).toBeVisible();
        await until(1);
        await pause(2500);
    });
    await page.keyboard.press('Escape');

    await step('retire', async (until) => {
        await click(button('Retire v2'));
        const box = dialog(page, 'Retire v2?');
        await type(box.getByLabel('Comment'), 'Back to version one for now');
        await until(0.6);
        await click(box.getByRole('button', { name: 'Retire', exact: true }));
        await expect(page.getByText('v2 is retired. v1 is active.')).toBeVisible();
    });

    await step('engine3', async (until) => {
        await callEngine(1, true);
        await until(1);
        await pause(1500);
    });
    await closeEngine();

    await step('coderules', async (until) => {
        await click(link('C# rules'));
        await expect(page.getByRole('row').nth(1)).toBeVisible();
        await until(0.45);
        await glide(page.getByRole('row').nth(1));
    });

    await step('history', async () => {
        await openFromList();
        await click(link('Version history'));
        await expect(page.getByRole('row').nth(2)).toBeVisible();
        await glide(page.getByRole('row').nth(1));
    });

    await step('audit', async (until) => {
        await click(link('Audit log'));
        await expect(page.getByRole('row').nth(1)).toBeVisible();
        await until(0.55);
        await page.mouse.wheel(0, 500);
        await pause(1800);
        await page.mouse.wheel(0, -500);
    });

    await step('outro', async () => {
        await click(link('Rule sets'));
        await expect(link('Loan eligibility')).toBeVisible();
    });

    await recorder.stop();
    writeFileSync(
        join(work, 'timeline.json'),
        JSON.stringify({ end: recorder.now(), frames: recorder.frames, steps: timeline }),
    );
    await context.close();
    guard.verify();
});
