// Builds the presentation from deck.mjs. See ../README.md.
//
//   node render.mjs pptx      the PowerPoint file, with the narration as speaker notes
//   node render.mjs frames    one picture per build step, and narration.json for the voice
//   node render.mjs video     the MP4, from the pictures and the voice
//
// PRESENTATION_WORK: a folder outside the repository. PPTX_TOOLS: a folder where `npm install pptxgenjs@4` ran.
// FFMPEG: the path to ffmpeg. APPLY_THEME (optional): a module that writes the theme colours into the .pptx.
import { spawnSync } from 'node:child_process';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join, resolve } from 'node:path';
import { pathToFileURL, fileURLToPath } from 'node:url';
import { color } from './kit.mjs';
import { crops, slides } from './deck.mjs';

const here = fileURLToPath(new URL('./', import.meta.url));
const out = resolve(here, '..');
const repository = resolve(here, '../../..');
const work = resolve(required('PRESENTATION_WORK'));
mkdirSync(join(work, 'images'), { recursive: true });

const FONT = 'Segoe UI';
const MONO = 'Consolas';
const PX = 144; // pixels per inch: 13.333 x 7.5 inches is 1920 x 1080.

function required(name) {
    const value = process.env[name];
    if (!value) throw new Error(`Set ${name}`);
    return value;
}

function ffmpeg(args, cwd = work) {
    const { status, error } = spawnSync(process.env.FFMPEG ?? 'ffmpeg', ['-y', '-v', 'error', ...args], {
        cwd,
        stdio: 'inherit',
    });
    if (status !== 0) throw new Error(String(error ?? `ffmpeg ended with ${status}`));
}

function cropImages() {
    for (const [name, [file, x, y, w, h]] of Object.entries(crops)) {
        ffmpeg(['-i', join(repository, 'docs/images/rule-studio', file), '-vf', `crop=${w}:${h}:${x}:${y}`,
            '-frames:v', '1', join(work, 'images', `${name}.png`)]);
    }
}

const stepsOf = (slide) => slide.say.length;

// Every element must appear at a step the voice reaches.
for (const [index, slide] of slides.entries()) {
    const late = slide.elements.find((element) => (element.step ?? 0) >= stepsOf(slide));
    if (late) throw new Error(`Slide ${index + 1}: an element has step ${late.step}, the voice has ${stepsOf(slide)}`);
}

// ---------------------------------------------------------------- PowerPoint

async function pptx() {
    cropImages();
    const load = createRequire(join(resolve(required('PPTX_TOOLS')), 'package.json'));
    const PptxGenJS = load('pptxgenjs');
    const pres = new PptxGenJS();
    pres.defineLayout({ name: 'WIDE', width: 13.333, height: 7.5 });
    pres.layout = 'WIDE';
    pres.title = 'Rule Studio';
    pres.theme = { headFontFace: FONT, bodyFontFace: FONT };

    // With APPLY_THEME, the main colours become theme colours, so PowerPoint can restyle the deck.
    const themed = process.env.APPLY_THEME !== undefined;
    const slots = {
        [color.ink]: 'tx1', [color.white]: 'bg1', [color.night]: 'tx2', [color.mist]: 'bg2',
        [color.emerald]: 'accent1', [color.violet]: 'accent2', [color.sky]: 'accent3',
        [color.amber]: 'accent4', [color.red]: 'accent5', [color.mint]: 'accent6',
    };
    const paint = (hex) => (themed ? (slots[hex] ?? hex) : hex);

    const title = (dark) => ({
        placeholder: {
            options: {
                name: 'title', type: 'title', x: 0.6, y: 0.45, w: 12.13, h: 0.75, margin: 0, fontSize: 36,
                bold: true, align: 'left', valign: 'middle', color: paint(dark ? color.white : color.ink),
            },
            text: 'Title',
        },
    });
    pres.defineSlideMaster({ title: 'LIGHT', background: { color: color.white }, objects: [title(false)] });
    pres.defineSlideMaster({ title: 'DARK', background: { color: color.night }, objects: [] });

    const sections = new Set();
    for (const slide of slides) {
        if (!sections.has(slide.section)) {
            sections.add(slide.section);
            pres.addSection({ title: slide.section });
        }
        const page = pres.addSlide({ masterName: slide.dark ? 'DARK' : 'LIGHT', sectionTitle: slide.section });
        if (slide.title) page.addText(slide.title, { placeholder: 'title' });
        for (const element of slide.elements) draw(pres, page, element, paint);
        page.addNotes(slide.say.join('\n\n'));
    }

    const target = join(out, 'rule-studio.pptx');
    await pres.writeFile({ fileName: target, compression: true });
    if (themed) {
        const { applyTheme } = createRequire(import.meta.url)(resolve(process.env.APPLY_THEME));
        await applyTheme(target, {
            name: 'Rule Studio', headFontFace: FONT, bodyFontFace: FONT,
            colors: {
                dk1: color.ink, lt1: color.white, dk2: color.night, lt2: color.mist,
                accent1: color.emerald, accent2: color.violet, accent3: color.sky,
                accent4: color.amber, accent5: color.red, accent6: color.mint,
                hlink: color.sky, folHlink: color.violet,
            },
        });
    }
    console.log(`${target}: ${slides.length} slides`);
}

function draw(pres, page, element, paint) {
    const { x, y, w, h } = element;
    if (element.type === 'box') {
        const kind = element.ellipse ? 'ellipse' : element.r ? 'roundRect' : 'rect';
        page.addShape(kind, {
            x, y, w, h,
            fill: element.fill ? { color: paint(element.fill) } : { color: 'FFFFFF', transparency: 100 },
            line: element.line ? { color: paint(element.line), width: 1.25 } : { type: 'none' },
            ...(kind === 'roundRect' ? { rectRadius: Math.min(element.r, h / 2) } : {}),
            ...(element.shadow
                ? { shadow: { type: 'outer', color: '0F172A', opacity: 0.12, blur: 8, offset: 2, angle: 90 } }
                : {}),
        });
    } else if (element.type === 'line') {
        const { x1, y1, x2, y2 } = element;
        page.addShape('line', {
            x: Math.min(x1, x2), y: Math.min(y1, y2), w: Math.abs(x2 - x1), h: Math.abs(y2 - y1),
            flipH: x2 < x1, flipV: y2 < y1,
            line: {
                color: paint(element.color), width: element.width ?? 2,
                ...(element.arrow ? { endArrowType: 'triangle' } : {}),
            },
        });
    } else if (element.type === 'image') {
        page.addImage({
            path: join(work, 'images', `${element.name}.png`), x, y, w, h,
            altText: `Rule Studio screenshot: ${element.name}`,
        });
    } else {
        const base = {
            fontSize: element.size,
            color: paint(element.color ?? color.ink),
            bold: element.bold ?? false,
            italic: element.italic ?? false,
            ...(element.mono ? { fontFace: MONO } : {}),
        };
        const content = typeof element.content === 'string'
            ? element.content
            : element.content.map((run) => ({
                text: run.t,
                options: { ...base, color: run.color, breakLine: run.br === true },
            }));
        page.addText(content, {
            x, y, w, h, ...base, isTextBox: true, margin: 0,
            align: element.align ?? 'left', valign: element.valign ?? 'top',
        });
    }
}

// ---------------------------------------------------------------- Pictures

const escape = (value) => value.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;');

function html(slide, step) {
    const at = (x, y, w, h) => `left:${x * PX}px;top:${y * PX}px;width:${w * PX}px;height:${h * PX}px;`;
    const shapes = slide.elements
        .filter((element) => (element.step ?? 0) <= step)
        .map((element) => {
            const { x, y, w, h } = element;
            if (element.type === 'box') {
                const radius = element.ellipse ? '50%' : `${Math.min(element.r ?? 0, h / 2) * PX}px`;
                return `<div style="${at(x, y, w, h)}border-radius:${radius};` +
                    `${element.fill ? `background:#${element.fill};` : ''}` +
                    `${element.line ? `box-shadow:inset 0 0 0 2.5px #${element.line};` : ''}` +
                    `${element.shadow ? 'filter:drop-shadow(0 4px 12px rgba(15,23,42,.12));' : ''}"></div>`;
            }
            if (element.type === 'image') {
                const source = readFileSync(join(work, 'images', `${element.name}.png`)).toString('base64');
                return `<img style="${at(x, y, w, h)}" src="data:image/png;base64,${source}">`;
            }
            if (element.type === 'line') {
                const [a, b, c, d] = [element.x1, element.y1, element.x2, element.y2].map((value) => value * PX);
                const width = (element.width ?? 2) * 2;
                const angle = Math.atan2(d - b, c - a);
                const head = 7 + width * 2.2;
                const tip = (turn) => `${c - head * Math.cos(angle + turn)},${d - head * Math.sin(angle + turn)}`;
                const end = element.arrow ? [c - head * 0.8 * Math.cos(angle), d - head * 0.8 * Math.sin(angle)] : [c, d];
                return `<svg style="${at(0, 0, 13.333, 7.5)}"><line x1="${a}" y1="${b}" x2="${end[0]}" y2="${end[1]}" ` +
                    `stroke="#${element.color}" stroke-width="${width}"/>` +
                    (element.arrow ? `<polygon points="${c},${d} ${tip(0.45)} ${tip(-0.45)}" fill="#${element.color}"/>` : '') +
                    '</svg>';
            }
            const inner = typeof element.content === 'string'
                ? escape(element.content)
                : element.content
                    .map((run) => `<span style="color:#${run.color}">${escape(run.t)}</span>${run.br ? '\n' : ''}`)
                    .join('');
            return textBox(at(x, y, w, h), inner, element);
        });
    if (slide.title) {
        shapes.unshift(textBox(at(0.6, 0.45, 12.13, 0.75), escape(slide.title), {
            size: 36, bold: true, valign: 'middle', color: color.ink,
        }));
    }
    return `<!doctype html><meta charset="utf-8"><style>
body{margin:0;width:1920px;height:1080px;overflow:hidden;position:relative;
background:#${slide.dark ? color.night : color.white};font-family:'${FONT}',sans-serif}
div,img,svg{position:absolute;display:block;overflow:visible}
.t{display:flex;flex-direction:column}.t>p{margin:0;white-space:pre-wrap;line-height:1.2}
</style>${shapes.join('\n')}`;
}

function textBox(position, inner, element) {
    const justify = element.valign === 'middle' ? 'center' : 'flex-start';
    return `<div class="t" style="${position}justify-content:${justify};text-align:${element.align ?? 'left'};` +
        `color:#${element.color ?? color.ink};font-size:${element.size * 2}px;` +
        `${element.bold ? 'font-weight:700;' : ''}${element.italic ? 'font-style:italic;' : ''}` +
        `${element.mono ? `font-family:${MONO},monospace;` : ''}"><p>${inner}</p></div>`;
}

async function frames() {
    cropImages();
    const load = createRequire(join(repository, 'tests/RuleStudio.Web.E2E/package.json'));
    const { chromium } = load('@playwright/test');
    const browser = await chromium.launch();
    const page = await browser.newPage({ viewport: { width: 1920, height: 1080 } });
    mkdirSync(join(work, 'frames'), { recursive: true });
    const narration = [];
    const overflows = [];
    for (const [index, slide] of slides.entries()) {
        for (let step = 0; step < stepsOf(slide); step++) {
            const id = `s${String(index + 1).padStart(2, '0')}-${step}`;
            await page.setContent(html(slide, step), { waitUntil: 'load' });
            await page.screenshot({ path: join(work, 'frames', `${id}.png`) });
            narration.push({ id, slide: index + 1, speech: slide.say[step] });
        }
        // The last picture holds every element: look for text that does not fit its box.
        const found = await page.evaluate(() =>
            [...document.querySelectorAll('.t')]
                .map((node) => {
                    const range = document.createRange();
                    range.selectNodeContents(node.firstChild);
                    const used = range.getBoundingClientRect();
                    const own = node.getBoundingClientRect();
                    return {
                        text: node.textContent.slice(0, 50),
                        high: Math.round(used.height - own.height),
                        wide: Math.round(used.width - own.width),
                    };
                })
                .filter((entry) => entry.high > 4 || entry.wide > 4));
        overflows.push(...found.map((entry) => ({ slide: index + 1, ...entry })));
    }
    await browser.close();
    writeFileSync(join(work, 'narration.json'), JSON.stringify(narration, null, 2));
    console.log(`${narration.length} pictures`);
    console.log(overflows.length ? overflows : 'All text fits its box');
}

// ---------------------------------------------------------------- Video

const FADE = 0.4;
const LEAD = 0.45; // silence before the voice starts on a picture
const TAIL = 0.45; // after it ends
const SLIDE_PAUSE = 0.5; // extra, on the last step of a slide

function video() {
    const narration = JSON.parse(readFileSync(join(work, 'narration.json'), 'utf8'));
    const seconds = JSON.parse(readFileSync(join(work, 'audio', 'durations.json'), 'utf8'));
    // starts[i] is when picture i begins to fade in; it stays until the next one has faded in.
    const starts = [];
    let clock = 0;
    for (const [index, entry] of narration.entries()) {
        starts.push(clock);
        const last = narration[index + 1]?.slide !== entry.slide;
        clock += LEAD + seconds[entry.id] + TAIL + (last ? SLIDE_PAUSE : 0);
    }
    const total = clock + 1;

    const args = [];
    const filters = [];
    narration.forEach((entry, index) => {
        const length = (starts[index + 1] ?? total) - starts[index] + FADE;
        args.push('-loop', '1', '-framerate', '25', '-t', length.toFixed(3), '-i', `frames/${entry.id}.png`);
        filters.push(`[${index}:v]format=yuv420p,settb=AVTB[p${index}]`);
    });
    let previous = 'p0';
    for (let index = 1; index < narration.length; index++) {
        filters.push(`[${previous}][p${index}]xfade=transition=fade:duration=${FADE}:offset=${starts[index].toFixed(3)}[x${index}]`);
        previous = `x${index}`;
    }
    filters.push(`[${previous}]fade=t=in:d=0.6,fade=t=out:st=${(total - 0.8).toFixed(3)}:d=0.8,`
        // xfade works only in 4:4:4; Windows and most players need 4:2:0.
        + 'format=yuv420p[v]');
    narration.forEach((entry, index) => {
        args.push('-i', `audio/${entry.id}.wav`);
        filters.push(`[${narration.length + index}:a]adelay=${Math.round((starts[index] + LEAD) * 1000)}:all=1[a${index}]`);
    });
    filters.push(`${narration.map((_, index) => `[a${index}]`).join('')}amix=inputs=${narration.length}:normalize=0,` +
        'loudnorm=I=-16:TP=-1.5:LRA=11,aresample=48000,apad[a]');

    // Subtitles as a track the viewer can switch on, one sentence at a time, timed by sentence length.
    const stamp = (value) => {
        const ms = Math.round(value * 1000);
        const two = (n) => String(n).padStart(2, '0');
        return `${two(Math.floor(ms / 3600000))}:${two(Math.floor(ms / 60000) % 60)}:${two(Math.floor(ms / 1000) % 60)},${String(ms % 1000).padStart(3, '0')}`;
    };
    const subtitles = [];
    narration.forEach((entry, index) => {
        const sentences = entry.speech.match(/[^.?!]+[.?!]+/g) ?? [entry.speech];
        const length = sentences.join('').length;
        let from = starts[index] + LEAD;
        for (const sentence of sentences) {
            const until = from + (seconds[entry.id] * sentence.length) / length;
            const written = sentence.trim().replaceAll('C sharp', 'C#').replaceAll('X or', 'XOR')
                .replaceAll('T L S', 'TLS').replaceAll('dot net ten', '.NET 10').replaceAll('Open Telemetry', 'OpenTelemetry');
            subtitles.push(`${subtitles.length + 1}\n${stamp(from)} --> ${stamp(until)}\n${written}\n`);
            from = until;
        }
    });
    writeFileSync(join(work, 'subtitles.srt'), subtitles.join('\n'));

    writeFileSync(join(work, 'filters.txt'), filters.join(';\n'));
    const target = join(out, 'rule-studio-presentation.mp4');
    ffmpeg([...args, '-i', 'subtitles.srt',
        '-/filter_complex', 'filters.txt', '-map', '[v]', '-map', '[a]', '-map', `${narration.length * 2}:s`,
        '-c:v', 'libx264', '-profile:v', 'high', '-preset', 'slow', '-tune', 'stillimage', '-crf', '24', '-r', '25',
        '-c:a', 'aac', '-b:a', '96k', '-ac', '1', '-c:s', 'mov_text', '-metadata:s:s:0', 'language=eng',
        '-t', total.toFixed(3), '-map_metadata', '-1', '-movflags', '+faststart', target]);
    console.log(`${pathToFileURL(target).pathname}: ${total.toFixed(0)} s`);
}

const command = { pptx, frames, video }[process.argv[2]];
if (!command) throw new Error('Use: node render.mjs pptx | frames | video');
await command();
