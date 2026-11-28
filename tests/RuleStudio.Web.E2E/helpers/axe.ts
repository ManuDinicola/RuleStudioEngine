// The accessibility check of one state of the screen (SPEC 2 section 13: WCAG 2.1 AA, no serious or critical issue).
import AxeBuilder from '@axe-core/playwright';
import { expect, type Page } from '@playwright/test';

/**
 * What React Flow draws of the diagram: the pane with its nodes and lines. The canvas is not held to this check, it has
 * to work by keyboard instead (SPEC 2 section 6.7). Everything around it, the minimap and controls included, is.
 */
const canvasSurface = '.react-flow__renderer';

/** Waits for dialogs and menus to finish fading in: half-transparent text would be measured as low contrast. */
async function animationsOver(page: Page): Promise<void> {
    await page.waitForFunction(() =>
        document
            .getAnimations()
            .every(
                (animation) =>
                    animation.playState !== 'running' ||
                    animation.effect?.getTiming().iterations === Infinity,
            ),
    );
}

/** Records a failure, and goes on, for every serious or critical issue of what the page shows now. */
export async function scan(page: Page, state: string): Promise<void> {
    await animationsOver(page);
    const { violations } = await new AxeBuilder({ page }).exclude(canvasSurface).analyze();
    const found = violations
        .filter(({ impact }) => impact === 'serious' || impact === 'critical')
        .map(
            ({ id, impact, help, nodes }) =>
                `${id} (${String(impact)}): ${help}\n` +
                nodes
                    .slice(0, 4)
                    .map((node) => `  ${node.target.join(' ')}\n    ${node.failureSummary ?? ''}`)
                    .join('\n'),
        );
    expect.soft(found, state).toEqual([]);
}
