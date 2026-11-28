// Smoke test: with 200 nodes the canvas still pans, zooms and drags. The limits are generous, for slow machines; the
// measured times are attached to the result.
import type { Page } from '@playwright/test';
import { expect, test } from '../helpers/fixtures.ts';
import { codeRule, decision, gate, graph, type GraphNode } from '../helpers/graphs.ts';
import { centre, node } from '../helpers/ui.ts';

/** The decision, an AND, 18 OR gates and their 180 rules: 200 nodes. */
function largeGraph() {
    const nodes: GraphNode[] = [decision(900, 2900), gate('n-root', 'and', 650, 2900)];
    const lines: [string, string, number?][] = [['n-root', 'decision']];
    for (let group = 0; group < 18; group++) {
        const orId = `n-or-${String(group)}`;
        nodes.push(gate(orId, 'or', 380, group * 330 + 140));
        lines.push([orId, 'n-root', (group + 1) * 10]);
        for (let rule = 0; rule < 10; rule++) {
            const ruleId = `n-r-${String(group)}-${String(rule)}`;
            nodes.push(
                codeRule(
                    ruleId,
                    'loan.has-guarantor',
                    (rule % 2) * 230 - 260,
                    group * 330 + Math.floor(rule / 2) * 64,
                ),
            );
            lines.push([ruleId, orId, (rule + 1) * 10]);
        }
    }
    return graph(nodes, lines);
}

const viewport = (page: Page) =>
    page
        .locator('.react-flow__viewport')
        .evaluate((element) => (element as HTMLElement).style.transform);

/** The longest time between two frames while `action` runs, in milliseconds. */
async function longestFrame(page: Page, action: () => Promise<void>): Promise<number> {
    await page.evaluate(() => {
        const state = window as unknown as { frames_: number[]; measuring: boolean };
        state.frames_ = [];
        state.measuring = true;
        let last = performance.now();
        const next = (now: number) => {
            state.frames_.push(now - last);
            last = now;
            if (state.measuring) {
                requestAnimationFrame(next);
            }
        };
        requestAnimationFrame(next);
    });
    await action();
    return page.evaluate(() => {
        const state = window as unknown as { frames_: number[]; measuring: boolean };
        state.measuring = false;
        return Math.round(Math.max(0, ...state.frames_));
    });
}

test('A canvas of 200 nodes stays responsive to pan, zoom and drag.', async ({
    page,
    api,
    unique,
}, info) => {
    const id = `perf-${unique}`;
    await api.ruleSet(id, largeGraph());
    const times: string[] = [];
    const timed = async (name: string, limit: number, action: () => Promise<void>) => {
        const started = Date.now();
        let frame = 0;
        frame = await longestFrame(page, action);
        const took = Date.now() - started;
        times.push(`${name}: ${String(took)} ms (longest frame ${String(frame)} ms)`);
        expect(took, name).toBeLessThan(limit);
        expect(frame, `${name}, longest frame`).toBeLessThan(1000);
    };

    let started = Date.now();
    await page.goto(`/rule-sets/${id}`);
    await expect(page.locator('.react-flow__node')).toHaveCount(200);
    await expect(node(page, 'decision')).toBeVisible();
    times.push(`open: ${String(Date.now() - started)} ms`);
    expect(Date.now() - started).toBeLessThan(15_000);

    const canvas = page.getByTestId('canvas');
    const box = (await canvas.boundingBox())!;
    const empty = { x: box.x + box.width * 0.93, y: box.y + 40 };

    await timed('zoom', 5000, async () => {
        const before = await viewport(page);
        const middle = await centre(canvas);
        await page.mouse.move(middle.x, middle.y);
        for (let step = 0; step < 5; step++) {
            await page.mouse.wheel(0, -240);
        }
        await expect.poll(() => viewport(page)).not.toBe(before);
    });

    await timed('pan', 5000, async () => {
        const before = await viewport(page);
        await page.mouse.move(empty.x, empty.y);
        await page.mouse.down();
        await page.mouse.move(empty.x - 250, empty.y + 180, { steps: 30 });
        await page.mouse.up();
        await expect.poll(() => viewport(page)).not.toBe(before);
    });

    await page.getByRole('button', { name: 'Fit View' }).click();
    // The fit is animated.
    await page.waitForTimeout(500);
    await timed('drag a node', 5000, async () => {
        const dragged = node(page, 'n-root');
        const start = await centre(dragged);
        await page.mouse.move(start.x, start.y);
        await page.mouse.down();
        await page.mouse.move(start.x + 120, start.y - 80, { steps: 30 });
        await page.mouse.up();
        await expect.poll(async () => (await centre(dragged)).x - start.x).toBeGreaterThan(80);
    });
    await expect(page.getByRole('button', { name: 'Undo' })).toBeEnabled();

    started = Date.now();
    await page.getByRole('button', { name: 'Undo' }).click();
    await expect(page.getByRole('button', { name: 'Redo' })).toBeEnabled();
    times.push(`undo: ${String(Date.now() - started)} ms`);

    console.log(`200 nodes, ${info.project.name}: ${times.join('; ')}`);
    info.annotations.push({ type: 'timings', description: times.join('; ') });
});
