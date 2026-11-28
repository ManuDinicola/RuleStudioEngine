// axe over every page and dialog (SPEC 2 section 13). The keyboard-only criterion is in acceptance.spec.ts.
import { scan } from '../helpers/axe.ts';
import { expect, roles, test } from '../helpers/fixtures.ts';
import { aged, ageGraph, gate, graph, decision, loanGraph } from '../helpers/graphs.ts';
import {
    dialog,
    jsonBox,
    node,
    openRuleSet,
    paste,
    publishFromEditor,
    tab,
} from '../helpers/ui.ts';

const clauses = [
    { field: 'applicant.age', operator: 'gte', value: 18 },
    { field: 'applicant.countryCode', operator: 'in', value: ['BE', 'LU'] },
    { field: 'applicant.isBlacklisted', operator: 'isFalse' },
    { field: 'amount', operator: 'between', value: [100, 5000] },
];

test('The pages and dialogs of the rule-set list have no serious or critical axe issue.', async ({
    page,
    api,
    unique,
}) => {
    const id = `axe-list-${unique}`;
    await api.ruleSet(id, ageGraph(18));

    await page.goto('/');
    await expect(page.getByRole('link', { name: id, exact: true })).toBeVisible();
    await scan(page, 'rule-set list');
    await page.keyboard.press('Tab');
    await scan(page, 'rule-set list with the skip link');
    await page.getByRole('searchbox').fill('no such rule set');
    await scan(page, 'rule-set list, nothing found');
    await page.getByRole('searchbox').fill('');

    await page.getByRole('button', { name: 'New rule set' }).click();
    let box = dialog(page, 'New rule set');
    await expect(box).toBeVisible();
    await scan(page, 'new rule set dialog');
    await box.getByRole('button', { name: 'Create' }).click();
    await scan(page, 'new rule set dialog with errors');
    await page.keyboard.press('Escape');

    await page.getByRole('button', { name: 'Import', exact: true }).click();
    box = dialog(page, 'Import a rule set');
    await expect(jsonBox(box, 'Definition (JSON)')).toBeAttached();
    await scan(page, 'import rule set dialog');
    await box.getByRole('button', { name: 'Import', exact: true }).click();
    await scan(page, 'import rule set dialog with errors');
    await page.keyboard.press('Escape');

    for (const name of ['Delete', 'Archive']) {
        await page.getByRole('button', { name: `${name} ${id}`, exact: true }).click();
        await expect(page.getByRole('dialog').or(page.getByRole('alertdialog'))).toBeVisible();
        await scan(page, `${name} rule set dialog`);
        await page.keyboard.press('Escape');
    }
});

test('The editor, its panels and its dialogs have no serious or critical axe issue.', async ({
    page,
    api,
    guard,
    unique,
}) => {
    const id = `axe-editor-${unique}`;
    const adult = `axe.adult-${unique}`;
    guard.expectStatus(422, /\/publish$/);
    guard.expectStatus(409, /\/draft$/);
    await api.createCondition(adult, clauses);
    await api.ruleSet(id, loanGraph(adult));
    await api.addTestCase(id, 'too young', aged(10), true);
    // A newer version, so that the node offers an update.
    const newer = await api.send('POST', `/api/v1/conditions/${adult}/versions`, {
        name: adult,
        match: 'any',
        clauses,
    });
    expect(newer.status(), await newer.text()).toBe(201);

    await openRuleSet(page, id);
    await scan(page, 'editor, formula tab');
    for (const nodeId of ['decision', 'n-or', 'n-not', 'n-adult', 'n-country', 'n-guarantor']) {
        await node(page, nodeId).click({ position: { x: 12, y: 12 } });
        await expect(
            page.getByRole('complementary', { name: 'Properties' }).getByRole('heading').first(),
        ).toBeVisible();
        await scan(page, `properties of ${nodeId}`);
    }
    await node(page, 'n-or').click({ modifiers: ['ControlOrMeta'], position: { x: 12, y: 12 } });
    await scan(page, 'properties of several nodes');

    await node(page, 'n-adult').click({ position: { x: 12, y: 12 } });
    await page.getByRole('button', { name: 'Edit condition' }).click();
    await expect(dialog(page, 'Edit condition').getByLabel('Name')).toBeVisible();
    await scan(page, 'condition editor opened from the canvas');
    await page.keyboard.press('Escape');
    await page.getByRole('button', { name: 'New condition' }).click();
    await expect(dialog(page, 'New condition')).toBeVisible();
    await scan(page, 'new condition from the palette');
    await page.keyboard.press('Escape');

    await tab(page, /^Problems/).click();
    await expect(page.getByRole('tabpanel')).toContainText('condition-outdated');
    await scan(page, 'problems tab with a warning');

    await tab(page, 'Test run').click();
    await expect(jsonBox(page, 'Test context (JSON)')).toBeAttached();
    await scan(page, 'test run tab');
    await page.getByRole('button', { name: 'Run', exact: true }).click();
    await expect(page.getByRole('region', { name: 'Test run result' })).toContainText('Decision:');
    await scan(page, 'test run with its result and the overlay');
    await page.getByRole('button', { name: 'Save as test case' }).click();
    await scan(page, 'save as test case');
    await page.keyboard.press('Escape');

    await tab(page, /^Test cases/).click();
    await page.getByRole('button', { name: 'Run all' }).click();
    await expect(page.getByText('0 passed, 1 failed')).toBeVisible();
    await scan(page, 'test cases with a failure');
    for (const name of ['Add test case', 'Edit too young', 'Delete too young']) {
        await page.getByRole('button', { name, exact: true }).click();
        await expect(page.getByRole('dialog').or(page.getByRole('alertdialog'))).toBeVisible();
        await scan(page, `dialog: ${name}`);
        await page.keyboard.press('Escape');
        await expect(page.getByRole('dialog').or(page.getByRole('alertdialog'))).toBeHidden();
    }

    await tab(page, 'JSON').click();
    await expect(page.getByRole('region', { name: 'Graph JSON' })).toBeVisible();
    await scan(page, 'JSON tab');
    await page.getByRole('button', { name: 'Import', exact: true }).click();
    const importing = dialog(page, 'Import a graph');
    await paste(page, importing, 'JSON to import', 'not json');
    await importing.getByRole('button', { name: 'Replace graph' }).click();
    await expect(importing.getByRole('alert')).toBeVisible();
    await scan(page, 'graph import dialog with an error');
    await page.keyboard.press('Escape');
    // Monaco keeps Escape to itself while it has the focus.
    if (await importing.isVisible()) {
        await importing.getByRole('button', { name: 'Cancel' }).click();
    }

    const refused = await publishFromEditor(page, 'With a failing case');
    await expect(refused.getByRole('list', { name: 'Failed test cases' })).toBeVisible();
    await scan(page, 'publish dialog, refused');
    await page.keyboard.press('Escape');

    await page.getByRole('button', { name: 'Discard draft' }).click();
    await scan(page, 'discard draft dialog');
    await page.keyboard.press('Escape');

    // Unsaved changes, a gate without inputs among them.
    await page.getByRole('button', { name: 'Add AND gate' }).click();
    await tab(page, /^Problems \([1-9]/).click();
    await scan(page, 'problems tab with problems');
    await page.getByRole('link', { name: 'Audit log' }).click();
    await expect(dialog(page, 'Leave without saving?')).toBeVisible();
    await scan(page, 'leave without saving dialog');
    await page.keyboard.press('Escape');

    await api.saveDraft(id, ageGraph(30));
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(dialog(page, 'Someone else saved this draft')).toBeVisible();
    await scan(page, 'save conflict dialog');
    await dialog(page, 'Someone else saved this draft')
        .getByRole('button', { name: 'Reload' })
        .click();

    // The empty canvas shows a hint over it.
    await api.saveDraft(id, graph([decision()], []));
    await page.reload();
    await expect(node(page, 'decision')).toBeVisible();
    await scan(page, 'editor with an empty canvas');
    await api.saveDraft(id, graph([decision(), gate('n-and', 'and', 400, 160)], []));
    await page.reload();
    await expect(node(page, 'n-and')).toBeVisible();
    await scan(page, 'editor with nodes in error');
});

test('Version history, a version, the read-only diagram and their dialogs have no serious or critical axe issue.', async ({
    page,
    openAs,
    api,
    unique,
}) => {
    const id = `axe-history-${unique}`;
    await api.createRuleSet(id);
    await api.addTestCase(id, 'seventy', aged(70), true);

    await page.goto(`/rule-sets/${id}/history`);
    await expect(page.getByText('No version was published yet.')).toBeVisible();
    await scan(page, 'history without versions');

    for (const age of [18, 19]) {
        await api.saveDraft(id, ageGraph(age));
        await api.publish(id);
    }
    await api.saveDraft(id, ageGraph(21));
    await page.reload();
    await expect(page.getByRole('button', { name: 'Retire v2' })).toBeVisible();
    await scan(page, 'history');

    await page.getByRole('button', { name: 'Compare v1' }).click();
    await expect(dialog(page, 'Compare v1').getByRole('combobox')).toBeVisible();
    await expect(dialog(page, 'Compare v1').getByText('Loading…')).toHaveCount(0);
    await scan(page, 'compare dialog');
    await page.keyboard.press('Escape');

    await page.getByRole('button', { name: 'Restore v1 as draft' }).click();
    await expect(dialog(page, 'Replace the draft?')).toBeVisible();
    await scan(page, 'restore dialog');
    await page.keyboard.press('Escape');

    await page.getByRole('button', { name: 'Retire v2' }).click();
    const box = dialog(page, 'Retire v2?');
    await scan(page, 'retire dialog');
    await box.getByLabel('Comment').fill('Too strict');
    await box.getByRole('button', { name: 'Retire', exact: true }).click();
    await expect(page.getByText('v2 is retired. v1 is active.')).toBeVisible();
    await scan(page, 'history with a retired version');

    await page.goto(`/rule-sets/${id}/versions/2`);
    await expect(node(page, 'decision')).toBeVisible();
    await scan(page, 'a version');

    const viewer = await openAs('vera', roles.viewer);
    await openRuleSet(viewer, id);
    await scan(viewer, 'read-only diagram');
    await tab(viewer, /^Test cases/).click();
    await expect(viewer.getByRole('rowheader', { name: 'seventy' })).toBeVisible();
    await scan(viewer, 'read-only test cases');
});

test('Conditions, C# rules, the audit log and the error pages have no serious or critical axe issue.', async ({
    page,
    openAs,
    api,
    guard,
    unique,
}) => {
    const id = `axe.library-${unique}`;
    await api.createCondition(id, clauses);

    await page.goto('/conditions');
    await expect(page.getByRole('rowheader', { name: id })).toBeVisible();
    await scan(page, 'conditions');
    await page.getByRole('button', { name: `Archive ${id}` }).click();
    await expect(dialog(page, 'Archive condition?')).toBeVisible();
    await scan(page, 'archive condition dialog');
    await page.keyboard.press('Escape');

    await page.getByRole('button', { name: 'New condition' }).click();
    let box = dialog(page, 'New condition');
    await box.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(box.getByText('This field is required.').first()).toBeVisible();
    await scan(page, 'new condition dialog with errors');
    await page.keyboard.press('Escape');

    await page.goto(`/conditions/${id}`);
    box = dialog(page, 'Edit condition');
    await expect(box.getByLabel('Name')).toBeVisible();
    await scan(page, 'edit condition dialog');
    await box.getByRole('button', { name: 'Run test' }).click();
    await expect(box.getByText(/TRUE|FALSE/).first()).toBeVisible();
    await scan(page, 'condition quick test result');

    const viewer = await openAs('vera', roles.viewer);
    await viewer.goto(`/conditions/${id}`);
    await expect(dialog(viewer, 'Condition').getByLabel('Name')).toBeVisible();
    await scan(viewer, 'condition, read-only');

    await page.goto('/code-rules');
    await expect(page.getByRole('row').nth(1)).toBeVisible();
    await scan(page, 'C# rules');

    await page.goto('/audit');
    await expect(page.getByRole('row').nth(1)).toBeVisible();
    await scan(page, 'audit log');
    await page.getByLabel('Entity id').fill('no-such-entity');
    await page.getByRole('button', { name: 'Apply filters' }).click();
    await expect(page.getByText('No event matches these filters.')).toBeVisible();
    await scan(page, 'audit log, nothing found');

    await page.goto('/no-such-page');
    await expect(page.getByText('There is no page at this address.')).toBeVisible();
    await scan(page, 'page not found');

    guard.expectStatus(404, /axe-missing/);
    await page.goto('/rule-sets/axe-missing');
    await expect(page.getByRole('alert').first()).toBeVisible({ timeout: 30_000 });
    await scan(page, 'a rule set that cannot be read');
});
