import {
    test as base,
    expect,
    type BrowserContext,
    type ConsoleMessage,
    type Page,
    type TestInfo,
} from '@playwright/test';
import { StudioApi } from './api.ts';
import { urls } from './env.mjs';

export const roles = {
    viewer: 'RuleStudio.Viewer',
    editor: 'RuleStudio.Editor',
    publisher: 'RuleStudio.Publisher',
} as const;

export type Role = (typeof roles)[keyof typeof roles];

/**
 * Fails a test on any CSP violation, uncaught error or console error of its pages. A browser logs every refused request
 * as a console error: a test that provokes one says so with `expectStatus`, for that status on that path only.
 */
export class Guard {
    private readonly problems: string[] = [];
    private readonly refusals: { status: number; path: RegExp }[] = [];

    async watch(context: BrowserContext): Promise<void> {
        // Runs before the page's own scripts. The console line also covers a violation Chromium does not log itself.
        await context.addInitScript(() => {
            document.addEventListener('securitypolicyviolation', (event) => {
                console.error(
                    `CSP violation: ${event.violatedDirective} blocked ${event.blockedURI}`,
                );
            });
        });
        context.on('console', (message) => {
            this.read(message);
        });
        context.on('weberror', (error) => {
            this.problems.push(`uncaught: ${error.error().stack ?? error.error().message}`);
        });
    }

    expectStatus(status: number, path: RegExp): void {
        this.refusals.push({ status, path });
    }

    private read(message: ConsoleMessage): void {
        const text = message.text();
        // Chromium reports a CSP violation as an error, or in a worker as a warning.
        if (message.type() !== 'error' && !/Content Security Policy/i.test(text)) {
            return;
        }
        const url = message.location().url;
        const refused = /Failed to load resource: .*status of (\d{3})/.exec(text);
        if (
            refused &&
            this.refusals.some(
                (known) => known.status === Number(refused[1]) && known.path.test(url),
            )
        ) {
            return;
        }
        this.problems.push(`${message.type()}: ${text} (${url})`);
    }

    verify(): void {
        expect(this.problems, 'CSP violations and console errors').toEqual([]);
    }
}

interface Fixtures {
    guard: Guard;
    /** Another browser window of its own, signed in as `user`. */
    openAs: (user: string, role: Role, baseURL?: string) => Promise<Page>;
    /** The API of the Studio, as a Publisher. */
    api: StudioApi;
    /** A suffix that keeps ids apart between tests, projects and runs. */
    unique: string;
}

export async function signIn(
    context: BrowserContext,
    user: string,
    role: Role,
    baseURL: string,
): Promise<void> {
    await context.addCookies([
        { name: 'dev-user', value: encodeURIComponent(`${user}|${role}`), url: baseURL },
    ]);
}

const tag = (info: TestInfo) =>
    `${info.project.name}-${Date.now().toString(36)}${Math.floor(Math.random() * 1296).toString(36)}`;

export const test = base.extend<Fixtures>({
    guard: [
        async ({ context }, use) => {
            const guard = new Guard();
            await guard.watch(context);
            await use(guard);
            guard.verify();
        },
        { auto: true },
    ],
    openAs: async ({ browser, guard, viewport }, use, info) => {
        const opened: BrowserContext[] = [];
        await use(async (user, role, baseURL = urls.studio) => {
            const context = await browser.newContext({
                baseURL,
                viewport,
                acceptDownloads: true,
                recordVideo: info.project.use.video === 'on' ? { dir: info.outputDir } : undefined,
            });
            opened.push(context);
            await guard.watch(context);
            await signIn(context, user, role, baseURL);
            return context.newPage();
        });
        for (const context of opened) {
            await context.close();
        }
    },
    api: async ({}, use) => {
        const api = await StudioApi.as('e2e-setup', roles.publisher);
        await use(api);
        await api.dispose();
    },
    unique: async ({}, use, info) => {
        await use(tag(info));
    },
});

export { expect };
