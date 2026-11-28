// What the tests do on the screen, in one place. The accessibility pass and the demo video reuse it.
import { expect, type Locator, type Page } from '@playwright/test';

/** Opens the editor (or the read-only diagram) of a rule set and waits for its nodes. */
export async function openRuleSet(page: Page, id: string): Promise<void> {
    await page.goto(`/rule-sets/${id}`);
    await expect(node(page, 'decision')).toBeVisible();
}

export const node = (page: Page, id: string): Locator =>
    page.locator(`.react-flow__node[data-id="${id}"]`);

/** The node that lists and screen readers call by this name. */
export const nodeNamed = (page: Page, name: string): Locator =>
    page.locator(`.react-flow__node[aria-label="${name}"]`);

export const output = (of: Locator): Locator => of.locator('.react-flow__handle.source');
export const input = (of: Locator): Locator => of.locator('.react-flow__handle.target');

export const edges = (page: Page): Locator => page.locator('.react-flow__edge');

/** Waits until an animated move of the view, such as after Auto layout, is over. */
export async function viewSettled(page: Page): Promise<void> {
    const view = page.locator('.react-flow__viewport');
    let last = '';
    await expect
        .poll(
            async () => {
                const before = last;
                last = (await view.getAttribute('style')) ?? '';
                return last === before;
            },
            { intervals: [250] },
        )
        .toBe(true);
}

export async function centre(of: Locator): Promise<{ x: number; y: number }> {
    const box = await of.boundingBox();
    expect(box, 'the element is on the screen').not.toBeNull();
    return { x: box!.x + box!.width / 2, y: box!.y + box!.height / 2 };
}

/** Presses the mouse on `from` and moves it onto `to`, without letting go. */
export async function drag(page: Page, from: Locator, to: Locator): Promise<void> {
    const start = await centre(from);
    await page.mouse.move(start.x, start.y);
    await page.mouse.down();
    const end = await centre(to);
    await page.mouse.move(end.x, end.y, { steps: 12 });
}

/** Draws a line from the output of one node to the input of another. */
export async function connect(page: Page, from: Locator, to: Locator): Promise<void> {
    await drag(page, output(from), input(to));
    await page.mouse.up();
}

export const tab = (page: Page, name: string | RegExp): Locator => page.getByRole('tab', { name });

/** The formula, from its tab in the editor or the read-only diagram, or from the version page. */
export const formula = (page: Page): Locator =>
    page.getByRole('region', { name: 'Formula' }).locator('code, p, pre').first();

/** The text box of a Monaco editor. */
export const jsonBox = (scope: Page | Locator, label: string): Locator =>
    scope.getByRole('textbox', { name: label });

/**
 * Replaces the text of a Monaco editor by pasting, as a person with text on the clipboard does. Typing key by key
 * would let Monaco add closing braces of its own.
 */
export async function paste(
    page: Page,
    scope: Page | Locator,
    label: string,
    text: string,
): Promise<void> {
    await page.context().grantPermissions(['clipboard-read', 'clipboard-write']);
    await page.evaluate((value) => navigator.clipboard.writeText(value), text);
    const box = jsonBox(scope, label);
    await box.focus();
    await page.keyboard.press('ControlOrMeta+A');
    await page.keyboard.press('ControlOrMeta+V');
}

/** What a Monaco editor holds, read as a person would copy it. */
export async function copied(page: Page, scope: Page | Locator, label: string): Promise<string> {
    await page.context().grantPermissions(['clipboard-read', 'clipboard-write']);
    await jsonBox(scope, label).focus();
    await page.keyboard.press('ControlOrMeta+A');
    await page.keyboard.press('ControlOrMeta+C');
    return page.evaluate(() => navigator.clipboard.readText());
}

export const dialog = (page: Page, name: string | RegExp): Locator =>
    page.getByRole('dialog', { name }).or(page.getByRole('alertdialog', { name }));

/** Publishes the saved draft from the editor's toolbar. Answers the dialog, which a refusal leaves open. */
export async function publishFromEditor(page: Page, comment: string): Promise<Locator> {
    await page.getByRole('toolbar').getByRole('button', { name: 'Publish' }).click();
    const box = dialog(page, 'Publish this draft');
    await box.getByLabel('Comment').fill(comment);
    await box.getByRole('button', { name: /^(Save and publish|Publish)$/ }).click();
    return box;
}

/** Presses Tab (or Shift+Tab) until the element has the focus. */
export async function tabTo(page: Page, target: Locator, key = 'Tab'): Promise<void> {
    for (let pressed = 0; pressed < 150; pressed++) {
        if (
            await target
                .evaluate((element) => element === document.activeElement)
                .catch(() => false)
        ) {
            return;
        }
        await page.keyboard.press(key);
    }
    throw new Error(`${String(target)} cannot be reached with ${key}`);
}
