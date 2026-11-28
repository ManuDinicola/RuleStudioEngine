// Films a page as numbered JPEG pictures at full device resolution (Playwright's video has the CSS size only, and
// looks blurry), and shows what a headless browser does not draw: the mouse pointer and its clicks.
import { mkdirSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import type { BrowserContext, Page } from '@playwright/test';

export interface Frame {
    file: string;
    /** Milliseconds after the start of the film. */
    at: number;
}

export class Recorder {
    readonly frames: Frame[] = [];
    private started = 0;
    private running = true;
    private loop: Promise<void> = Promise.resolve();

    constructor(
        private readonly page: Page,
        private readonly folder: string,
    ) {}

    now(): number {
        return Date.now() - this.started;
    }

    start(): void {
        rmSync(this.folder, { recursive: true, force: true });
        mkdirSync(this.folder, { recursive: true });
        this.started = Date.now();
        this.loop = this.film();
    }

    async stop(): Promise<void> {
        this.running = false;
        await this.loop;
    }

    private async film(): Promise<void> {
        let last: Buffer | undefined;
        while (this.running) {
            const at = this.now();
            let picture: Buffer | undefined;
            try {
                picture = await this.page.screenshot({ type: 'jpeg', quality: 92, caret: 'initial' });
            } catch {
                // A page that is just navigating cannot be photographed: the picture before it stays.
            }
            if (picture && !last?.equals(picture)) {
                const file = `${String(this.frames.length).padStart(6, '0')}.jpg`;
                writeFileSync(join(this.folder, file), picture);
                this.frames.push({ file, at });
                last = picture;
            }
            await new Promise((resolve) => setTimeout(resolve, 20));
        }
    }
}

/** A pointer that follows the mouse and rings on a click. Styles are set from script, which the CSP allows. */
export async function showPointer(context: BrowserContext): Promise<void> {
    await context.addInitScript(() => {
        const made = (styles: Partial<CSSStyleDeclaration>) => {
            const element = document.createElement('div');
            element.setAttribute('aria-hidden', 'true');
            Object.assign(element.style, {
                position: 'fixed',
                zIndex: '2147483647',
                pointerEvents: 'none',
                borderRadius: '50%',
                ...styles,
            });
            return element;
        };
        const dot = made({
            width: '18px',
            height: '18px',
            margin: '-9px 0 0 -9px',
            background: 'rgba(245, 158, 11, 0.75)',
            border: '2px solid white',
            boxShadow: '0 0 4px rgba(0, 0, 0, 0.5)',
        });
        const move = (x: number, y: number) => {
            dot.style.left = `${String(x)}px`;
            dot.style.top = `${String(y)}px`;
            try {
                sessionStorage.setItem('demo-pointer', JSON.stringify([x, y]));
            } catch {
                // A blank page has no storage.
            }
        };
        let kept: string | null = null;
        try {
            kept = sessionStorage.getItem('demo-pointer');
        } catch {
            // A blank page has no storage.
        }
        const [x = 800, y = 400] = JSON.parse(kept ?? '[]') as number[];
        move(x, y);
        for (const type of ['mousemove', 'dragover'] as const) {
            window.addEventListener(
                type,
                (event) => {
                    move(event.clientX, event.clientY);
                },
                true,
            );
        }
        window.addEventListener(
            'mousedown',
            (event) => {
                const ring = made({
                    left: `${String(event.clientX - 20)}px`,
                    top: `${String(event.clientY - 20)}px`,
                    width: '34px',
                    height: '34px',
                    border: '3px solid rgb(245, 158, 11)',
                });
                document.documentElement.append(ring);
                setTimeout(() => {
                    ring.remove();
                }, 350);
            },
            true,
        );
        // Dialogs and overlays are added later: the pointer is kept last, above them.
        setInterval(() => {
            if (document.body && document.documentElement.lastElementChild !== dot) {
                document.documentElement.append(dot);
            }
        }, 200);
    });
}
