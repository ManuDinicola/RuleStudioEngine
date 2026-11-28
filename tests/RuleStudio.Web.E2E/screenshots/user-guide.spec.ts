// Takes the pictures of docs/rule-studio.md. All data is fictitious. It uses fixed ids, so it needs a new stack.
import { fileURLToPath } from 'node:url';
import type { Page } from '@playwright/test';
import { StudioApi } from '../helpers/api.ts';
import { expect, roles, test } from '../helpers/fixtures.ts';
import { aged, isAdult, loanGraph, specContext } from '../helpers/graphs.ts';
import { dialog, node, openRuleSet, paste, tab, viewSettled } from '../helpers/ui.ts';

const folder = fileURLToPath(new URL('../../../docs/images/rule-studio/', import.meta.url));

async function shot(page: Page, name: string): Promise<void> {
    await expect(page.getByText('Loading…')).toHaveCount(0);
    await page.screenshot({ path: `${folder}${name}.png`, animations: 'disabled', caret: 'hide' });
}

test('The pictures of the user guide.', async ({ openAs }) => {
    const user = 'demo.publisher';
    const api = await StudioApi.as(user, roles.publisher);
    const id = 'loan-eligibility-demo';
    const adult = 'applicant.is-adult';
    await api.createCondition(adult, isAdult, 'Applicant is an adult');
    await api.ruleSet(id, loanGraph(adult), 'Loan eligibility (demo)');
    await api.addTestCase(id, 'Adult with guarantor', specContext, true);
    await api.addTestCase(id, 'Minor', aged(16), false);
    await api.publish(id, 'First version');
    const changed = loanGraph(adult);
    changed.nodes.find((n) => n.id === 'n-country')!.parameters = { countries: ['BE', 'LU'] };
    await api.saveDraft(id, changed);
    await api.publish(id, 'The Netherlands are no longer accepted');

    const page = await openAs(user, roles.publisher);
    await page.goto('/');
    await expect(page.getByRole('link', { name: 'Loan eligibility (demo)' })).toBeVisible();
    await shot(page, 'rule-sets');

    await openRuleSet(page, id);
    await page.getByRole('button', { name: 'Auto layout' }).click();
    await viewSettled(page);
    await node(page, 'n-country').click();
    await expect(tab(page, /^Test cases \(2\)/)).toBeVisible();
    await shot(page, 'editor');

    await tab(page, 'Test run').click();
    await paste(page, page, 'Test context (JSON)', JSON.stringify(specContext, null, 2));
    await page.getByRole('button', { name: 'Run', exact: true }).click();
    const result = page.getByRole('region', { name: 'Test run result' });
    await expect(result).toContainText('Decision:');
    await shot(page, 'test-run');

    await tab(page, /^Test cases/).click();
    await page.getByRole('button', { name: 'Run all' }).click();
    await expect(page.getByText('2 passed, 0 failed')).toBeVisible();
    await shot(page, 'test-cases');

    // Auto layout changed the canvas, so the button offers to save first.
    await page.getByRole('toolbar').getByRole('button', { name: 'Publish' }).click();
    await expect(dialog(page, 'Publish this draft')).toBeVisible();
    await shot(page, 'publish');
    await page.keyboard.press('Escape');

    await api.saveDraft(id, loanGraph(adult));
    await page.goto(`/rule-sets/${id}/history`);
    await expect(page.getByRole('button', { name: 'Retire v2' })).toBeVisible();
    await shot(page, 'history');
    await page.getByRole('button', { name: 'Compare v1' }).click();
    await expect(dialog(page, 'Compare v1').getByRole('combobox')).toBeVisible();
    await shot(page, 'compare');

    await page.goto(`/conditions/${adult}`);
    const form = dialog(page, 'Edit condition');
    await expect(form.getByRole('button', { name: 'Run test' })).toBeVisible();
    await shot(page, 'condition');

    for (const [path, name] of [
        ['/code-rules', 'code-rules'],
        ['/audit', 'audit'],
    ] as const) {
        await page.goto(path);
        await expect(page.getByRole('row').nth(1)).toBeVisible();
        await shot(page, name);
    }
    await api.dispose();
});
