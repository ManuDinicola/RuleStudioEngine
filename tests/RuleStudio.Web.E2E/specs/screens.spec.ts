// What earlier tasks never tried in a real browser (their reports name each), beyond the acceptance criteria.
import { readFile } from 'node:fs/promises';
import { expect, roles, test } from '../helpers/fixtures.ts';
import {
    aged,
    ageGraph,
    codeRule,
    condition,
    decision,
    gate,
    graph,
    isAdult,
    loanGraph,
    specContext,
} from '../helpers/graphs.ts';
import {
    centre,
    copied,
    dialog,
    jsonBox,
    node,
    nodeNamed,
    openRuleSet,
    paste,
    tab,
} from '../helpers/ui.ts';

test('The graph import dialog takes text typed or pasted as soon as its editor is there.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ui-import-${unique}`;
    await api.ruleSet(id, ageGraph(18));
    await openRuleSet(page, id);
    await tab(page, 'JSON').click();

    // One line, so that Monaco's closing braces and quotes are typed over and add nothing.
    const wanted = JSON.stringify(
        graph(
            [decision(), codeRule('n-typed', 'loan.has-guarantor', 100, 100)],
            [['n-typed', 'decision']],
        ),
    );
    const open = page.getByRole('button', { name: 'Import', exact: true });
    const box = dialog(page, 'Import a graph');
    // The first time Monaco is loaded too. Typing key by key without a pause is the hardest on the editor.
    for (let attempt = 0; attempt < 4; attempt++) {
        await open.click();
        await jsonBox(box, 'JSON to import').focus();
        await page.keyboard.type(wanted);
        expect(await copied(page, box, 'JSON to import'), `attempt ${String(attempt + 1)}`).toBe(
            wanted,
        );
        await box.getByRole('button', { name: 'Cancel' }).click();
        await expect(box).toBeHidden();
    }

    await open.click();
    await paste(page, box, 'JSON to import', wanted);
    await box.getByRole('button', { name: 'Replace graph' }).click();
    await expect(box).toBeHidden();
    await expect(node(page, 'n-typed')).toBeVisible();
    await expect(node(page, 'n-age')).toHaveCount(0);
    await page.getByRole('button', { name: 'Undo' }).click();
    await expect(node(page, 'n-age')).toBeVisible();
});

test('The rule-set import dialog sends exactly what was typed as soon as its editor was there.', async ({
    page,
    unique,
}) => {
    const id = `ui-ruleset-import-${unique}`;
    const definition = JSON.stringify({
        id: 'typed',
        version: 1,
        contextSchema: 'loan-application',
        evaluationMode: 'ShortCircuit',
        expression: { kind: 'rule', rule: 'loan.has-guarantor' },
    });
    await page.goto('/');
    await page.getByRole('button', { name: 'Import', exact: true }).click();
    const box = dialog(page, 'Import a rule set');
    await box.getByLabel('Id', { exact: true }).fill(id);
    await box.getByLabel('Name').fill('Typed');
    await jsonBox(box, 'Definition (JSON)').focus();
    await page.keyboard.type(definition);
    const sent = page.waitForRequest(/\/api\/v1\/rule-sets\/import$/);
    await box.getByRole('button', { name: 'Import', exact: true }).click();
    expect((await sent).postData()).toContain(`"definition":${definition}}`);
    await expect(page).toHaveURL(new RegExp(`/rule-sets/${id}$`));
    await expect(nodeNamed(page, 'Has guarantor')).toBeVisible();
});

test('The editor exports the canvas as it is, and a version exports as a SPEC 1 definition.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ui-export-${unique}`;
    await api.ruleSet(id, ageGraph(18));
    await api.addTestCase(id, 'forty', aged(40), true);
    await api.publish(id);
    await openRuleSet(page, id);
    await page.getByRole('button', { name: 'Add OR gate' }).click();
    await tab(page, 'JSON').click();
    let downloading = page.waitForEvent('download');
    await page.getByRole('button', { name: 'Export', exact: true }).click();
    const canvas = await downloading;
    expect(canvas.suggestedFilename()).toBe(`${id}-graph.json`);
    const exported = JSON.parse(await readFile(await canvas.path(), 'utf8')) as {
        nodes: unknown[];
    };
    expect(exported.nodes).toHaveLength(3);

    // Leaving with the unsaved gate asks first.
    await page.getByRole('link', { name: 'Rule sets', exact: true }).click();
    await dialog(page, 'Leave without saving?')
        .getByRole('button', { name: 'Leave without saving' })
        .click();
    await page.goto(`/rule-sets/${id}/versions/1`);
    downloading = page.waitForEvent('download');
    await page.getByRole('button', { name: /^Export/ }).click();
    expect(JSON.parse(await readFile(await (await downloading).path(), 'utf8'))).toMatchObject({
        id,
        version: 1,
        contextSchema: 'loan-application',
        expression: { kind: 'rule', rule: 'applicant.minimum-age' },
    });
});

test('A test run can be saved as a test case, and the test cases tab adds, edits, runs and deletes.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ui-cases-${unique}`;
    await api.ruleSet(id, ageGraph(18));
    await openRuleSet(page, id);

    await tab(page, 'Test run').click();
    await paste(page, page, 'Test context (JSON)', JSON.stringify(aged(30)));
    await page.getByRole('button', { name: 'Run', exact: true }).click();
    await expect(page.getByRole('region', { name: 'Test run result' })).toContainText(
        'Decision: TRUE',
    );
    await page.getByRole('button', { name: 'Save as test case' }).click();
    const save = dialog(page, 'Save as test case');
    // The decision of the run is offered.
    await expect(save.getByLabel('Expected decision')).toHaveValue('true');
    await save.getByLabel('Name').fill('thirty');
    await save.getByRole('button', { name: 'Save test case' }).click();
    await expect(page.getByText('Test case “thirty” saved.')).toBeVisible();

    await tab(page, 'Test cases (1)').click();
    await page.getByRole('button', { name: 'Add test case' }).click();
    const add = dialog(page, 'Add test case');
    await add.getByLabel('Name').fill('a child');
    await add.getByLabel('Expected decision').selectOption('true');
    await paste(page, add, 'Test context (JSON)', JSON.stringify(aged(10)));
    await add.getByRole('button', { name: 'Save test case' }).click();
    await expect(add).toBeHidden();
    await page.getByRole('button', { name: 'Run all' }).click();
    await expect(page.getByText('1 passed, 1 failed')).toBeVisible();

    await page.getByRole('button', { name: 'Edit a child' }).click();
    const edit = dialog(page, 'Edit test case');
    await expect(edit.locator('.view-lines')).toContainText('applicant');
    expect(JSON.parse(await copied(page, edit, 'Test context (JSON)'))).toEqual(aged(10));
    await edit.getByLabel('Expected decision').selectOption('false');
    await edit.getByRole('button', { name: 'Save test case' }).click();
    await expect(edit).toBeHidden();
    await page.getByRole('button', { name: 'Run all' }).click();
    await expect(page.getByText('2 passed, 0 failed')).toBeVisible();

    await page.getByRole('button', { name: 'Delete a child' }).click();
    await dialog(page, 'Delete test case')
        .getByRole('button', { name: 'Delete', exact: true })
        .click();
    await expect(tab(page, 'Test cases (1)')).toBeVisible();
});

test('A Viewer runs a test on the read-only diagram and reads each reason on hover.', async ({
    openAs,
    api,
    unique,
}) => {
    const id = `ui-viewer-${unique}`;
    const adult = `ui.viewer-adult-${unique}`;
    await api.createCondition(adult, isAdult, `Adult ${unique}`);
    await api.ruleSet(id, loanGraph(adult));
    const page = await openAs('victor', roles.viewer);
    await openRuleSet(page, id);
    await tab(page, 'Test run').click();
    await paste(page, page, 'Test context (JSON)', JSON.stringify(specContext));
    await page.getByRole('button', { name: 'Run', exact: true }).click();
    await expect(node(page, 'decision')).toContainText('TRUE');
    await expect(page.getByRole('button', { name: 'Save as test case' })).toHaveCount(0);
    const reason = node(page, 'n-country').getByRole('tooltip', { includeHidden: true });
    await expect(reason).toBeHidden();
    await node(page, 'n-country').hover();
    await expect(reason).toBeVisible();
    await expect(reason).toHaveText('FR is not in [BE, LU, NL]');
});

test('A click on a problem selects its node and moves it to the middle of the canvas.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ui-problem-${unique}`;
    // A gate without inputs, far away from the middle.
    await api.ruleSet(
        id,
        graph(
            [
                decision(1600, 900),
                codeRule('n-a', 'loan.has-guarantor', 0, 0),
                gate('n-empty', 'or', 0, 900),
            ],
            [
                ['n-a', 'decision'],
                ['n-empty', 'decision'],
            ],
        ),
    );
    await openRuleSet(page, id);
    await tab(page, /^Problems/).click();
    const canvas = page.getByTestId('canvas');
    const away = async () => {
        const [middle, at] = await Promise.all([centre(canvas), centre(node(page, 'n-empty'))]);
        return Math.hypot(middle.x - at.x, middle.y - at.y);
    };
    expect(await away()).toBeGreaterThan(100);
    await page
        .getByRole('tabpanel')
        .getByRole('button')
        .filter({ hasText: /, OR:/ })
        .first()
        .click();
    await expect.poll(away).toBeLessThan(5);
    await expect(node(page, 'n-empty')).toHaveClass(/selected/);
});

test('The conditions library creates a new version and archives a condition that nothing uses.', async ({
    page,
    api,
    unique,
}) => {
    const used = `ui.used-${unique}`;
    const unused = `ui.unused-${unique}`;
    await api.createCondition(used, isAdult, `Used ${unique}`);
    await api.createCondition(unused, isAdult, `Unused ${unique}`);
    await api.ruleSet(
        `ui-uses-${unique}`,
        graph([decision(), condition('n-c', used, 1, 100, 100)], [['n-c', 'decision']]),
    );

    await page.goto('/conditions');
    await page.getByRole('link', { name: `Edit Used ${unique}` }).click();
    const form = dialog(page, 'Edit condition');
    await form.getByLabel('Value of clause 1').fill('25');
    await form.getByLabel('Comment (optional)').fill('Older');
    await form.getByRole('button', { name: 'Run test' }).click();
    await form.getByRole('button', { name: 'Save new version' }).click();
    await expect(form).toBeHidden();
    const row = page.getByRole('row').filter({ hasText: used });
    await expect(row).toContainText('v2');
    // In use: it cannot be archived.
    await expect(row.getByRole('button', { name: /^Archive/ })).toHaveCount(0);

    await page.getByRole('button', { name: `Archive Unused ${unique}` }).click();
    await dialog(page, 'Archive condition?')
        .getByRole('button', { name: 'Archive', exact: true })
        .click();
    await expect(page.getByRole('row').filter({ hasText: unused })).toHaveCount(0);
});

test('Pages whose address holds a dotted id load directly and reload.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ui.dotted.loan-${unique}`;
    const adult = `ui.dotted.adult-${unique}`;
    await api.createCondition(adult, isAdult, `Dotted ${unique}`);
    await api.ruleSet(id, ageGraph(18));
    await api.addTestCase(id, 'forty', aged(40), true);
    await api.publish(id);
    for (const [path, shows] of [
        [`/rule-sets/${id}`, 'Drag onto the canvas, or press Enter.'],
        [`/rule-sets/${id}/history`, 'Version history'],
        [`/rule-sets/${id}/versions/1`, 'Published by'],
        [`/conditions/${adult}`, 'Edit condition'],
    ] as const) {
        for (const load of [() => page.goto(path), () => page.reload()]) {
            const answer = await load();
            expect(answer?.status(), path).toBe(200);
            await expect(page.getByText(shows).first(), path).toBeVisible();
        }
    }
});
