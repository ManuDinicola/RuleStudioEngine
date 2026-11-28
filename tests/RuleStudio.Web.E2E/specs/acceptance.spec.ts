// One test for each acceptance criterion of SPEC 2 section 14, named after it.
import { readFile } from 'node:fs/promises';
import { StudioApi } from '../helpers/api.ts';
import { urls } from '../helpers/env.mjs';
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
import { engineServes, evaluate, restartEngine, serviceLogs, sql } from '../helpers/stack.ts';
import {
    centre,
    connect,
    dialog,
    drag,
    edges,
    formula,
    input,
    node,
    nodeNamed,
    openRuleSet,
    output,
    paste,
    publishFromEditor,
    tab,
    tabTo,
    viewSettled,
} from '../helpers/ui.ts';

test('From an empty canvas, a user drags two code rules and an AND gate, connects them to the Decision, and gets zero problems and the formula `A AND B`.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ac01-${unique}`;
    await api.createRuleSet(id);
    // Without a test case the list holds the warning "no test cases"; with one, zero means zero.
    await api.addTestCase(id, 'anyone', specContext, true);
    await openRuleSet(page, id);
    await expect(page.locator('.react-flow__node')).toHaveCount(1);

    const canvas = page.getByTestId('canvas');
    const size = (await canvas.boundingBox())!;
    for (const [item, x, y] of [
        ['Add Has guarantor', 0.12, 0.25],
        ['Add Is blacklisted', 0.12, 0.65],
        ['Add AND gate', 0.45, 0.45],
    ] as const) {
        await page
            .getByRole('button', { name: item })
            .dragTo(canvas, { targetPosition: { x: size.width * x, y: size.height * y } });
    }
    await expect(page.locator('.react-flow__node')).toHaveCount(4);
    // A dropped node may cover another. Auto layout puts them apart and brings every handle onto the screen.
    await page.getByRole('button', { name: 'Auto layout' }).click();
    await viewSettled(page);

    const and = nodeNamed(page, 'AND');
    await connect(page, nodeNamed(page, 'Has guarantor'), and);
    await expect(edges(page)).toHaveCount(1);
    await connect(page, nodeNamed(page, 'Is blacklisted'), and);
    await expect(edges(page)).toHaveCount(2);
    await connect(page, and, node(page, 'decision'));
    await expect(edges(page)).toHaveCount(3);

    await expect(tab(page, /^Formula/)).toHaveAttribute('aria-selected', 'true');
    await expect(page.getByText('has-guarantor AND is-blacklisted', { exact: true })).toBeVisible();
    await tab(page, 'Problems (0)').click();
    await expect(page.getByText('No problems.')).toBeVisible();
});

test('Drawing a second input into NOT, an edge into a rule, or a cycle is refused while dragging.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ac02-${unique}`;
    await api.ruleSet(
        id,
        graph(
            [
                decision(900, 150),
                codeRule('n-a', 'loan.has-guarantor', 40, 40),
                codeRule('n-b', 'applicant.is-blacklisted', 40, 260),
                gate('n-not', 'not', 360, 40),
                gate('n-and', 'and', 360, 260),
                gate('n-or', 'or', 640, 260),
            ],
            [
                ['n-a', 'n-not', 10],
                ['n-and', 'n-or', 10],
            ],
        ),
    );
    await openRuleSet(page, id);
    await expect(edges(page)).toHaveCount(2);

    // That a valid target is offered shows that the refusals below are not a drag that never started.
    await drag(page, output(node(page, 'n-b')), input(node(page, 'n-and')));
    await expect(input(node(page, 'n-and'))).toHaveClass(/\bvalid\b/);
    await expect(node(page, 'n-and')).not.toHaveClass(/grayscale/);
    await page.keyboard.press('Escape');
    await page.mouse.move(5, 5);
    await page.mouse.up();
    await expect(edges(page)).toHaveCount(2);

    const refused = async (from: string, target: string, onto: 'input' | 'body') => {
        const to = node(page, target);
        await drag(page, output(node(page, from)), onto === 'input' ? input(to) : to);
        await expect(to).toHaveClass(/grayscale/);
        if (onto === 'input') {
            await expect(input(to)).toHaveClass(/connectingto/);
            await expect(input(to)).not.toHaveClass(/\bvalid\b/);
        }
        await page.mouse.up();
        await expect(edges(page)).toHaveCount(2);
        await expect(to).not.toHaveClass(/grayscale/);
    };
    // A second input into NOT.
    await refused('n-b', 'n-not', 'input');
    // An edge into a rule: a rule has no input to drop on, and its card refuses the line.
    await expect(input(node(page, 'n-a'))).toHaveCount(0);
    await refused('n-b', 'n-a', 'body');
    // A cycle: AND already feeds OR.
    await refused('n-or', 'n-and', 'input');
});

test('A C# rule card shows a lock; its panel shows description and a parameters form; nothing in the UI or API can change its logic.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ac03-${unique}`;
    await api.ruleSet(
        id,
        graph(
            [
                decision(),
                codeRule('n-country', 'applicant.country-in', 100, 100, { countries: ['BE'] }),
            ],
            [['n-country', 'decision']],
        ),
    );
    await openRuleSet(page, id);
    await expect(node(page, 'n-country').getByRole('img', { name: 'Logic locked' })).toBeVisible();

    await node(page, 'n-country').click();
    const panel = page.getByRole('complementary', { name: 'Properties' });
    await expect(panel).toContainText('Applicant lives in one of the configured countries');
    await expect(panel).toContainText('Logic is defined in C# and cannot be edited here.');
    await expect(panel.getByRole('list', { name: /Values of/ })).toContainText('BE');
    // The only controls are the parameters, where the output goes, and deleting the node from the canvas.
    const box = panel.getByRole('textbox');
    await expect(box).toHaveCount(1);
    await box.fill('LU');
    await box.press('Enter');
    await expect(panel.getByRole('list', { name: /Values of/ })).toContainText('LU');

    await page.goto('/code-rules');
    const table = page.getByRole('main');
    await expect(table).toContainText('Country in list');
    await expect(table.getByRole('textbox')).toHaveCount(0);
    await expect(table.getByRole('button')).toHaveCount(0);

    // The API describes no way to write a code rule, and answers none: neither Studio's nor the engine's.
    const described = (await (await api.get('/openapi/v1.json')).json()) as {
        paths: Record<string, Record<string, unknown>>;
    };
    const ruleOperations = Object.entries(described.paths)
        .filter(([path]) => /code-rules/.test(path))
        .flatMap(([path, operations]) => Object.keys(operations).map((verb) => `${verb} ${path}`));
    expect(ruleOperations).toEqual(['get /api/v1/catalog/code-rules']);
    for (const method of ['POST', 'PUT', 'PATCH', 'DELETE']) {
        for (const path of [
            '/api/v1/catalog/code-rules',
            '/api/v1/catalog/code-rules/applicant.country-in',
        ]) {
            const answer = await api.send(method, path, {});
            expect([404, 405], `Studio ${method} ${path}`).toContain(answer.status());
        }
        for (const path of ['/api/v1/rules', '/api/v1/rules/applicant.country-in']) {
            const answer = await page.request.fetch(`${urls.engine}${path}`, { method });
            expect([404, 405], `engine ${method} ${path}`).toContain(answer.status());
        }
    }
});

test('Creating condition `applicant.is-adult` offers only number operators for `applicant.age`; a value `abc` is rejected before saving.', async ({
    page,
}, info) => {
    // Both browsers share one stack, so only the first can take the id as the criterion spells it.
    const id =
        info.project.name === 'chromium'
            ? 'applicant.is-adult'
            : `applicant.is-adult-${info.project.name}`;
    const posted: string[] = [];
    page.on('request', (request) => {
        if (request.method() === 'POST' && /\/api\/v1\/conditions$/.test(request.url())) {
            posted.push(request.postData() ?? '');
        }
    });

    await page.goto('/conditions');
    await page.getByRole('button', { name: 'New condition' }).click();
    const form = dialog(page, 'New condition');
    await form.getByLabel('Name', { exact: true }).fill(`Is adult ${info.project.name}`);
    await form.getByLabel('Id', { exact: true }).fill(id);
    await form.getByLabel('Context schema').selectOption('loan-application');
    await form.getByLabel('Field of clause 1').selectOption('applicant.age');
    const operators = form.getByLabel('Operator of clause 1');
    await expect(operators.locator('option')).toHaveText([
        '=',
        '!=',
        '<',
        '<=',
        '>',
        '>=',
        'between',
        'in',
        'not in',
    ]);
    await operators.selectOption('gte');
    await form.getByLabel('Value of clause 1').fill('abc');
    await form.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(form.getByText('Enter a number.')).toBeVisible();
    await expect(form.getByLabel('Value of clause 1')).toHaveAttribute('aria-invalid', 'true');
    expect(posted, 'nothing was sent').toEqual([]);

    await form.getByLabel('Value of clause 1').fill('18');
    await form.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(form).toBeHidden();
    await expect(page.getByRole('table')).toContainText(id);
    expect(posted).toHaveLength(1);
});

test('Editing a condition creates version 2; a rule set pinned to version 1 shows "v2 available" and is unchanged until updated.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ac05-${unique}`;
    const adult = `ac05.adult-${unique}`;
    await api.createCondition(adult, isAdult, `Adult ${unique}`);
    await api.ruleSet(
        id,
        graph([decision(), condition('n-adult', adult, 1, 100, 100)], [['n-adult', 'decision']]),
    );
    const before = await api.draft(id);

    await page.goto(`/conditions/${adult}`);
    const form = dialog(page, 'Edit condition');
    await form.getByLabel('Value of clause 1').fill('21');
    await form.getByRole('button', { name: 'Save new version' }).click();
    await expect(form).toBeHidden();
    const detail = await api.json<{ versions: { version: number }[] }>(
        `/api/v1/conditions/${adult}`,
    );
    expect(detail.versions.map((known) => known.version).sort()).toEqual([1, 2]);

    await openRuleSet(page, id);
    const card = node(page, 'n-adult');
    await expect(card).toContainText('v2 available');
    await expect(card).toContainText('v1');
    await expect(card).toContainText('applicant.age >= 18');
    // Unchanged: the stored draft is the very same one.
    expect(await api.draft(id)).toEqual(before);

    await card.getByRole('button', { name: /^Update .* to v2$/ }).click();
    await expect(card).not.toContainText('v2 available');
    await expect(card).toContainText('applicant.age >= 21');
    expect(await api.draft(id)).toEqual(before);
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(page.getByText('Draft saved.')).toBeAttached();
    const after = await api.draft(id);
    expect(after.graph.nodes.find((known) => known.id === 'n-adult')?.condition?.version).toBe(2);
});

test('Test run with the context of SPEC 1 section 6.1 shows TRUE and matches section 11: `n-country` and `n-blacklisted` red (not satisfied, `n-country` with reason `FR is not in [BE, LU, NL]`), every other node green.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ac06-${unique}`;
    const adult = `ac06.adult-${unique}`;
    await api.createCondition(adult, isAdult, `Adult ${unique}`);
    await api.ruleSet(id, loanGraph(adult));
    await openRuleSet(page, id);

    await tab(page, 'Test run').click();
    await paste(page, page, 'Test context (JSON)', JSON.stringify(specContext, null, 2));
    await page.getByRole('button', { name: 'Run', exact: true }).click();
    await expect(page.getByRole('region', { name: 'Test run result' })).toContainText(
        'Decision: TRUE',
    );
    await expect(node(page, 'decision')).toContainText('TRUE');

    const red = ['n-country', 'n-blacklisted'];
    const all = [
        'decision',
        'n-and',
        'n-adult',
        'n-or',
        'n-country',
        'n-guarantor',
        'n-not',
        'n-blacklisted',
    ];
    for (const nodeId of all) {
        const frame = node(page, nodeId).locator('[data-result]');
        const expected = red.includes(nodeId) ? 'NotSatisfied' : 'Satisfied';
        await expect(frame, nodeId).toHaveAttribute('data-result', expected);
        // The colour as the browser paints it: the ring is a box shadow of Tailwind's red-600 or green-600.
        await expect(frame, nodeId).toHaveClass(
            red.includes(nodeId) ? /ring-red-600/ : /ring-green-600/,
        );
        await expect(frame, nodeId).not.toHaveCSS('box-shadow', 'none');
    }
    const reason = node(page, 'n-country').getByRole('tooltip', { includeHidden: true });
    await expect(reason).toBeHidden();
    await node(page, 'n-country').hover();
    await expect(reason).toBeVisible();
    await expect(reason).toHaveText('FR is not in [BE, LU, NL]');
});

test('Publish is refused while there is a problem of severity error, a failing test case, or no test case.', async ({
    page,
    api,
    guard,
    unique,
}) => {
    const id = `ac07-${unique}`;
    guard.expectStatus(422, /\/publish$/);
    const versions = async () =>
        (await api.json<{ versions: unknown[] }>(`/api/v1/rule-sets/${id}`)).versions;

    // A problem of severity error: a gate with no input.
    await api.ruleSet(
        id,
        graph([decision(), gate('n-and', 'and', 400, 160)], [['n-and', 'decision']]),
    );
    const { id: caseId } = await api.addTestCase(id, 'forty', aged(40), true);
    await openRuleSet(page, id);
    let box = await publishFromEditor(page, 'With a problem');
    await expect(box.getByRole('alert')).toContainText(/gate|input/i);
    expect(await versions()).toEqual([]);
    await page.keyboard.press('Escape');

    // A failing test case.
    await api.saveDraft(id, ageGraph(50));
    await page.reload();
    box = await publishFromEditor(page, 'With a failing case');
    await expect(box.getByRole('list', { name: 'Failed test cases' })).toContainText('forty');
    await expect(box.getByRole('list', { name: 'Failed test cases' })).toContainText(
        'expected TRUE',
    );
    expect(await versions()).toEqual([]);
    await page.keyboard.press('Escape');

    // No test case.
    const removed = await api.send('DELETE', `/api/v1/rule-sets/${id}/test-cases/${caseId}`);
    expect(removed.status()).toBe(204);
    await page.reload();
    box = await publishFromEditor(page, 'Without a case');
    await expect(box.getByRole('alert')).toContainText(/at least one test case/i);
    expect(await versions()).toEqual([]);
    await page.keyboard.press('Escape');

    // With all three put right, the same button publishes.
    await api.addTestCase(id, 'sixty', aged(60), true);
    await page.reload();
    await publishFromEditor(page, 'All is well now');
    await expect(page.getByText('Published as v1.')).toBeVisible();
    expect(await versions()).toHaveLength(1);
});

test('With four-eyes on, the last editor of a draft cannot publish it (403 `four-eyes-required`).', async ({
    openAs,
    guard,
    unique,
}) => {
    const id = `ac08-${unique}`;
    guard.expectStatus(403, /\/publish$/);
    const alice = await StudioApi.as('alice', roles.publisher, urls.fourEyes);
    await alice.ruleSet(id, ageGraph(18));
    await alice.addTestCase(id, 'forty', aged(40), true);

    const hers = await openAs('alice', roles.publisher, urls.fourEyes);
    await openRuleSet(hers, id);
    const answered = hers.waitForResponse(/\/publish$/);
    const box = await publishFromEditor(hers, 'My own change');
    const answer = await answered;
    expect(answer.status()).toBe(403);
    expect(((await answer.json()) as { type: string }).type).toMatch(/four-eyes-required$/);
    await expect(box.getByRole('alert')).toContainText(/last (edited|saved|editor)/i);
    expect((await alice.json<{ versions: unknown[] }>(`/api/v1/rule-sets/${id}`)).versions).toEqual(
        [],
    );

    const his = await openAs('bob', roles.publisher, urls.fourEyes);
    await openRuleSet(his, id);
    await publishFromEditor(his, 'Checked by a second person');
    await expect(his.getByText('Published as v1.')).toBeVisible();
    await alice.dispose();
});

test('After publishing v4, `POST /api/v1/evaluations` on the engine uses v4 within 5 s without restart; after retiring v4, it uses v3 within 5 s.', async ({
    page,
    api,
    request,
    unique,
}, info) => {
    const id = `ac09-${unique}`;
    await api.createRuleSet(id);
    await api.addTestCase(id, 'seventy', aged(70), true);
    for (const age of [18, 19, 20]) {
        await api.saveDraft(id, ageGraph(age));
        await api.publish(id, `At least ${String(age)}`);
    }
    await engineServes(request, id, 3, aged(20));

    await api.saveDraft(id, ageGraph(21));
    await openRuleSet(page, id);
    await publishFromEditor(page, 'At least twenty-one');
    await expect(page.getByText('Published as v4.')).toBeVisible();
    const published = await engineServes(request, id, 4, aged(20));
    expect(await (await evaluate(request, id, aged(20))).json()).toMatchObject({ decision: false });

    await page.goto(`/rule-sets/${id}/history`);
    await page.getByRole('button', { name: 'Retire v4' }).click();
    const box = dialog(page, 'Retire v4?');
    await expect(box).toContainText('v3 becomes the active version.');
    await box.getByLabel('Comment').fill('Too strict');
    await box.getByRole('button', { name: 'Retire', exact: true }).click();
    await expect(page.getByText('v4 is retired. v3 is active.')).toBeVisible();
    const retired = await engineServes(request, id, 3, aged(20));
    expect(await (await evaluate(request, id, aged(20))).json()).toMatchObject({ decision: true });
    info.annotations.push({
        type: 'propagation',
        description: `v4 after ${String(published)} ms, v3 again after ${String(retired)} ms`,
    });
});

test('Removing a C# rule used by a published version: the engine still starts, that rule set answers 503 `ruleset-unavailable`, others work; Studio marks the version as broken.', async ({
    page,
    api,
    request,
    unique,
}) => {
    test.setTimeout(150_000);
    const broken = `ac10-broken-${unique}`;
    const healthy = `ac10-healthy-${unique}`;
    for (const id of [broken, healthy]) {
        await api.ruleSet(id, ageGraph(18));
        await api.addTestCase(id, 'forty', aged(40), true);
        await api.publish(id);
        await engineServes(request, id, 1, aged(40));
    }

    // As if the engine were deployed without a rule that the published version uses.
    const changed = sql(
        `update rules.rule_set_version
            set expression = replace(expression::text, 'applicant.minimum-age', 'applicant.removed-rule')::jsonb,
                graph = replace(graph::text, 'applicant.minimum-age', 'applicant.removed-rule')::jsonb
          where rule_set_id = '${broken}' and version = 1;`,
    );
    expect(changed).toContain('UPDATE 1');
    // Restarting waits for /health/ready: the engine starts.
    await restartEngine();

    const refused = await evaluate(request, broken, aged(40));
    expect(refused.status()).toBe(503);
    expect(((await refused.json()) as { type: string }).type).toMatch(/ruleset-unavailable$/);
    await engineServes(request, healthy, 1, aged(40));

    await page.goto(`/rule-sets/${broken}/history`);
    await expect(page.getByRole('row').filter({ hasText: 'v1' })).toContainText('Broken');
    await page.goto(`/rule-sets/${broken}/versions/1`);
    await expect(page.getByRole('main')).toContainText('Broken');
    await page.goto(`/rule-sets/${healthy}/history`);
    await expect(page.getByRole('row').filter({ hasText: 'v1' })).toContainText('Published');
    await expect(page.getByRole('main')).not.toContainText('Broken');
});

test('Two users edit the same draft: the second save gets 409 and the UI offers Reload, with export of the local graph first.', async ({
    openAs,
    api,
    guard,
    unique,
}) => {
    const id = `ac11-${unique}`;
    guard.expectStatus(409, /\/draft$/);
    await api.ruleSet(id, ageGraph(18));
    const first = await openAs('alice', roles.editor);
    const second = await openAs('bob', roles.editor);
    await openRuleSet(first, id);
    await openRuleSet(second, id);

    await first.getByRole('button', { name: 'Add OR gate' }).click();
    await first.keyboard.press('Control+s');
    await expect(first.getByText('Draft saved.')).toBeAttached();

    await second.getByRole('button', { name: 'Add XOR gate' }).click();
    const answered = second.waitForResponse(
        (response) => response.request().method() === 'PUT' && /\/draft$/.test(response.url()),
    );
    await second.getByRole('button', { name: 'Save', exact: true }).click();
    expect((await answered).status()).toBe(409);

    const box = dialog(second, 'Someone else saved this draft');
    await expect(box.getByRole('button', { name: 'Reload' })).toBeVisible();
    const downloading = second.waitForEvent('download');
    await box.getByRole('button', { name: 'Export my graph' }).click();
    const download = await downloading;
    expect(download.suggestedFilename()).toBe(`${id}-graph.json`);
    const mine = JSON.parse(await readFile(await download.path(), 'utf8')) as {
        nodes: { operator?: string }[];
    };
    expect(mine.nodes.map((known) => known.operator).filter(Boolean)).toEqual(['xor']);

    await box.getByRole('button', { name: 'Reload' }).click();
    await expect(box).toBeHidden();
    await expect(nodeNamed(second, 'OR')).toBeVisible();
    await expect(nodeNamed(second, 'XOR')).toHaveCount(0);
    expect(
        (await api.draft(id)).graph.nodes.map((known) => known.operator).filter(Boolean),
    ).toEqual(['or']);
});

// The same criterion when there is no stored draft: a publish or a retirement meanwhile is a conflict too.
test('A first save after someone else published is refused, and Reload shows what was published.', async ({
    openAs,
    api,
    guard,
    unique,
}) => {
    const id = `new-etag-${unique}`;
    guard.expectStatus(409, /\/draft$/);
    await api.createRuleSet(id);
    await api.addTestCase(id, 'seventy', aged(70), true);
    await api.saveDraft(id, ageGraph(18));
    await api.publish(id);

    const page = await openAs('alice', roles.editor);
    await openRuleSet(page, id);
    await api.saveDraft(id, ageGraph(19));
    await api.publish(id);

    await page.getByRole('button', { name: 'Add XOR gate' }).click();
    const answered = page.waitForResponse(
        (response) => response.request().method() === 'PUT' && /\/draft$/.test(response.url()),
    );
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    const answer = await answered;
    expect(answer.status()).toBe(409);
    expect(answer.headers()['cache-control']).toBe('no-store');

    const box = dialog(page, 'This rule set changed while you were editing');
    await expect(box.getByRole('button', { name: 'Export my graph' })).toBeVisible();
    await box.getByRole('button', { name: 'Reload' }).click();
    await expect(box).toBeHidden();
    await expect(nodeNamed(page, 'XOR')).toHaveCount(0);
    await expect(page.getByText('Active version v2, no draft')).toBeVisible();
});

test('A Viewer sees everything read-only; write endpoints return 403 for them.', async ({
    openAs,
    api,
    unique,
}) => {
    const id = `ac12-${unique}`;
    const adult = `ac12.adult-${unique}`;
    await api.createCondition(adult, isAdult, `Adult ${unique}`);
    await api.ruleSet(id, loanGraph(adult));
    await api.addTestCase(id, 'the spec example', specContext, true);
    await api.publish(id);
    await api.saveDraft(id, loanGraph(adult));

    const page = await openAs('victor', roles.viewer);
    const writes =
        /^(New rule set|Import|Delete.*|Archive.*|New condition|Edit.*|Save.*|Publish|Retire.*|Restore.*|Discard.*|Undo|Redo|Auto layout|Add.*|Update.*|Replace.*)$/;
    const readOnly = async (where: string) => {
        await expect(page.getByRole('button', { name: writes }), where).toHaveCount(0);
    };
    const seen = async (path: string, text: string | RegExp) => {
        await page.goto(path);
        await expect(page.getByRole('main')).toContainText(text);
        // The tables fill after the page shows.
        await page.waitForLoadState('networkidle');
        await readOnly(path);
    };
    await seen('/', id);
    await seen(`/rule-sets/${id}/history`, 'v1');
    await seen(`/rule-sets/${id}/versions/1`, 'Published by');
    await seen('/conditions', adult);
    await seen('/code-rules', 'Country in list');
    await seen('/audit', 'e2e-setup');

    await page.goto(`/conditions/${adult}`);
    const box = dialog(page, 'Condition');
    await expect(box.getByLabel('Value of clause 1')).toBeDisabled();
    await readOnly('condition dialog');
    await box.getByRole('button', { name: 'Close' }).first().click();

    await openRuleSet(page, id);
    await readOnly('diagram');
    await expect(page.getByRole('complementary', { name: 'Palette' })).toHaveCount(0);
    await expect(tab(page, 'JSON')).toHaveCount(0);
    const card = node(page, 'n-country');
    const start = await centre(card);
    const place = await card.getAttribute('style');
    await page.mouse.move(start.x, start.y);
    await page.mouse.down();
    await page.mouse.move(start.x + 60, start.y + 40, { steps: 5 });
    await page.mouse.up();
    expect(await card.getAttribute('style'), 'the node does not move').toBe(place);
    await tab(page, /^Test cases/).click();
    await expect(page.getByRole('table')).toContainText('the spec example');
    await readOnly('test cases');

    // Every operation the API describes that writes, enumerated from what it serves.
    const viewer = await StudioApi.as('victor', roles.viewer);
    const described = (await (await viewer.get('/openapi/v1.json')).json()) as {
        paths: Record<string, Record<string, unknown>>;
    };
    // These POSTs change nothing: SPEC 2 section 11 gives them to a Viewer.
    const reading = [
        '/api/v1/rule-sets/{id}/draft/validate',
        '/api/v1/rule-sets/{id}/draft/test-run',
        '/api/v1/rule-sets/{id}/test-cases/run',
        '/api/v1/conditions/{id}/evaluate',
    ];
    let checked = 0;
    for (const [template, operations] of Object.entries(described.paths)) {
        for (const verb of Object.keys(operations)) {
            if (verb === 'get' || reading.includes(template)) {
                continue;
            }
            const path = template
                .replace('{id}', template.includes('conditions') ? adult : id)
                .replace('{version}', '1')
                .replace('{caseId}', '00000000-0000-7000-8000-000000000000');
            const answer = await viewer.send(verb.toUpperCase(), path, {}, { 'If-Match': '"new"' });
            expect(answer.status(), `${verb} ${path}`).toBe(403);
            checked++;
        }
    }
    expect(checked).toBeGreaterThanOrEqual(14);
    await viewer.dispose();
});

test('Every create, save, publish, retire, restore, archive, import and test-case change appears in the audit log with user and time, and no context data.', async ({
    page,
    unique,
}) => {
    const id = `ac13-${unique}`;
    const actor = `auditor-${unique}`;
    const secret = 'ZQXSECRET';
    const context = { ...aged(40), applicant: { ...aged(40).applicant, countryCode: secret } };
    const api = await StudioApi.as(actor, roles.publisher);
    const ok = async (
        method: string,
        path: string,
        body?: unknown,
        headers?: Record<string, string>,
    ) => {
        const answer = await api.send(method, path, body, headers);
        expect(answer.ok(), `${method} ${path}: ${await answer.text()}`).toBe(true);
        return answer;
    };
    const started = Date.now();

    await api.ruleSet(id, ageGraph(18));
    const created = await api.addTestCase(id, 'forty', context, true);
    await ok('PUT', `/api/v1/rule-sets/${id}/test-cases/${created.id}`, {
        name: 'forty, renamed',
        context,
        expectedDecision: true,
    });
    const extra = await api.addTestCase(id, 'to be deleted', context, true);
    await ok('DELETE', `/api/v1/rule-sets/${id}/test-cases/${extra.id}`);
    // A run with the same data: it changes nothing and records nothing.
    await ok('POST', `/api/v1/rule-sets/${id}/draft/test-run`, {
        graph: ageGraph(18),
        context,
    });
    await api.publish(id);
    await api.saveDraft(id, ageGraph(19));
    await api.publish(id);
    await ok('POST', `/api/v1/rule-sets/${id}/versions/2/retire`, { comment: 'Back to v1' });
    const { etag } = await api.draft(id);
    await ok('POST', `/api/v1/rule-sets/${id}/versions/1/restore`, undefined, { 'If-Match': etag });
    const definition = (await (
        await ok('GET', `/api/v1/rule-sets/${id}/export`)
    ).json()) as unknown;
    await ok('POST', '/api/v1/rule-sets/import', {
        id: `${id}-copy`,
        name: 'Imported copy',
        description: null,
        definition,
    });
    await ok('POST', `/api/v1/rule-sets/${id}/archive`);

    const log = await api.json<{
        items: { action: string; actor: string; occurredAt: string; entityId: string }[];
        total: number;
    }>(`/api/v1/audit?actor=${actor}&pageSize=200`);
    const actions = new Set(log.items.map((item) => item.action));
    expect([...actions]).toEqual(
        expect.arrayContaining([
            'RuleSetCreated',
            'DraftSaved',
            'Published',
            'Retired',
            'Restored',
            'Archived',
            'Imported',
            'TestCaseCreated',
            'TestCaseUpdated',
            'TestCaseDeleted',
        ]),
    );
    for (const item of log.items) {
        expect(item.actor).toBe(actor);
        const at = Date.parse(item.occurredAt);
        expect(at).toBeGreaterThan(started - 60_000);
        expect(at).toBeLessThan(Date.now() + 60_000);
    }
    expect(JSON.stringify(log)).not.toContain(secret);

    await page.goto('/audit');
    await page.getByLabel('User', { exact: true }).fill(actor);
    await page.getByRole('button', { name: 'Apply filters' }).click();
    const rows = page.getByRole('table').locator('tbody').getByRole('row');
    await expect(rows).toHaveCount(log.total);
    for (const action of actions) {
        await expect(rows.filter({ hasText: action }).first()).toContainText(actor);
    }
    for (const row of await rows.all()) {
        await expect(row).toContainText(actor);
        await expect(row).toContainText(/\d{1,2} [A-Z][a-z]{2} \d{4}, \d{2}:\d{2}/);
    }
    await expect(page.getByRole('main')).not.toContainText(secret);
    expect(
        sql(`select count(*) from rules.audit_event e where e::text like '%${secret}%';`).trim(),
    ).toBe('0');
    expect(serviceLogs()).not.toContain(secret);
    await api.dispose();
});

test('Export of a version and re-import as a new rule set gives the same formula and the same test results.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ac14-${unique}`;
    const copy = `ac14-copy-${unique}`;
    const adult = `ac14.adult-${unique}`;
    const cases = [
        ['the spec example', specContext, true],
        ['a child', aged(12), false],
        // Wrong on purpose, so that "the same results" is more than "all pass". It is added after publishing.
        ['a wrong expectation', aged(30), false],
    ] as const;
    await api.createCondition(adult, isAdult, `Adult ${unique}`);
    await api.ruleSet(id, loanGraph(adult));
    for (const [name, context, expected] of cases.slice(0, 2)) {
        await api.addTestCase(id, name, context, expected);
    }
    await api.publish(id);
    await api.addTestCase(id, ...cases[2]);

    await page.goto(`/rule-sets/${id}/history`);
    const downloading = page.waitForEvent('download');
    await page.getByRole('button', { name: 'Export v1' }).click();
    const exported = await readFile(await (await downloading).path(), 'utf8');
    expect(JSON.parse(exported)).toMatchObject({ id, version: 1 });

    await page.goto('/');
    await page.getByRole('button', { name: 'Import', exact: true }).click();
    const box = dialog(page, 'Import a rule set');
    await box.getByLabel('Id', { exact: true }).fill(copy);
    await box.getByLabel('Name').fill('Re-imported');
    // As soon as the editor is there.
    await paste(page, box, 'Definition (JSON)', exported);
    await box.getByRole('button', { name: 'Import', exact: true }).click();
    await expect(page).toHaveURL(new RegExp(`/rule-sets/${copy}$`));
    for (const [name, context, expected] of cases) {
        await api.addTestCase(copy, name, context, expected);
    }

    const seen = async (ruleSet: string) => {
        await openRuleSet(page, ruleSet);
        const text = await formula(page).innerText();
        await tab(page, /^Test cases \(3\)$/).click();
        await page.getByRole('button', { name: 'Run all' }).click();
        await expect(page.getByText('2 passed, 1 failed')).toBeVisible();
        const results = await page
            .getByRole('table')
            .locator('tbody')
            .getByRole('row')
            .allInnerTexts();
        return { text, results };
    };
    const original = await seen(id);
    expect(original.text).toContain(' AND ');
    expect(await seen(copy)).toEqual(original);
});

test('A user can add a gate, connect it, reorder its inputs and save using only the keyboard.', async ({
    page,
    api,
    unique,
}) => {
    const id = `ac15-${unique}`;
    await api.ruleSet(
        id,
        graph(
            [
                decision(),
                codeRule('n-a', 'loan.has-guarantor', 60, 60),
                codeRule('n-b', 'applicant.is-blacklisted', 60, 260),
            ],
            [],
        ),
    );
    await openRuleSet(page, id);
    // From here on, only the keyboard.
    await tabTo(page, page.getByRole('button', { name: 'Add AND gate' }));
    await page.keyboard.press('Enter');
    await expect(nodeNamed(page, 'AND')).toBeVisible();
    const gateId = (await nodeNamed(page, 'AND').getAttribute('data-id'))!;

    const panel = page.getByRole('complementary', { name: 'Properties' });
    const connectTo = async (nodeId: string, target: string) => {
        await tabTo(page, node(page, nodeId));
        await page.keyboard.press('Enter');
        await expect(panel).toBeFocused();
        const select = panel.getByLabel('Output connects to');
        await tabTo(page, select);
        // Typing the start of an option picks it, in a closed list.
        await page.keyboard.type(target);
        await expect(select.locator('option:checked')).toHaveText(target);
    };
    await connectTo(gateId, 'Decision');
    await connectTo('n-a', 'AND');
    await connectTo('n-b', 'AND');
    await expect(edges(page)).toHaveCount(3);

    await tabTo(page, node(page, gateId), 'Shift+Tab');
    await page.keyboard.press('Enter');
    const inputs = panel
        .getByRole('list', { name: 'Inputs (run order)' })
        .locator('[data-input-name]');
    await expect(inputs).toHaveText(['Has guarantor', 'Is blacklisted']);
    await tabTo(page, panel.getByRole('button', { name: 'Move Is blacklisted up' }));
    await page.keyboard.press('Enter');
    await expect(inputs).toHaveText(['Is blacklisted', 'Has guarantor']);
    await expect(panel.getByRole('button', { name: 'Move Is blacklisted up' })).toBeFocused();

    await tabTo(page, page.getByRole('button', { name: 'Save', exact: true }), 'Shift+Tab');
    await page.keyboard.press('Enter');
    await expect(page.getByText('Draft saved.')).toBeAttached();

    const saved = (await api.draft(id)).graph;
    expect(
        saved.edges
            .filter((edge) => edge.target === gateId)
            .sort((a, b) => a.order! - b.order!)
            .map((edge) => edge.source),
    ).toEqual(['n-b', 'n-a']);
    expect(saved.edges.some((edge) => edge.source === gateId && edge.target === 'decision')).toBe(
        true,
    );
});
