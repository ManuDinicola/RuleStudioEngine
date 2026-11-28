// Makes docs/demo/rule-studio-demo.webm from what the walkthrough filmed: the pictures, a band with the captions
// below them and, when voice.py has run, the voice. Needs ffmpeg: set FFMPEG when it is not on the PATH.
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { work } from './work.mjs';

const folder = fileURLToPath(new URL('../../../docs/demo/', import.meta.url));
const read = (file) => JSON.parse(readFileSync(file, 'utf8'));
const { end, frames, steps } = read(join(work, 'timeline.json'));
const narration = read(new URL('./narration.json', import.meta.url));
const voiced = existsSync(join(work, 'audio', 'durations.json'));

// Each picture stays until the next one.
const pictures = ['ffconcat version 1.0'];
frames.forEach((frame, index) => {
    const from = index === 0 ? 0 : frame.at;
    const until = frames[index + 1]?.at ?? end;
    pictures.push(`file 'frames/${frame.file}'`, `duration ${((until - from) / 1000).toFixed(3)}`);
});
pictures.push(`file 'frames/${frames.at(-1).file}'`);
writeFileSync(join(work, 'pictures.txt'), pictures.join('\n'));

const time = (ms) => {
    const part = (value) => String(value).padStart(2, '0');
    const hundredths = Math.round(ms / 10);
    return `0:${part(Math.floor(hundredths / 6000))}:${part(Math.floor(hundredths / 100) % 60)}.${part(hundredths % 100)}`;
};
const captions = steps.map(
    (step) =>
        `Dialogue: 0,${time(step.start)},${time(step.end)},Caption,,0,0,0,,${narration.find((known) => known.id === step.id).caption}`,
);
writeFileSync(
    join(work, 'captions.ass'),
    `[Script Info]
ScriptType: v4.00+
PlayResX: 1920
PlayResY: 1080

[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Caption,Segoe UI,46,&H00FFFFFF,&H00FFFFFF,&H00000000,&H00000000,-1,0,0,0,100,100,0,0,1,0,0,2,40,40,20,1

[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
${captions.join('\n')}
`,
);

const args = ['-y', '-v', 'error', '-f', 'concat', '-i', 'pictures.txt'];
const filters = [
    '[0:v]fps=25,scale=1920:984,pad=1920:1080:0:0:color=0x0f172a,ass=captions.ass,format=yuv420p[v]',
];
if (voiced) {
    steps.forEach((step, index) => {
        args.push('-i', `audio/${step.id}.wav`);
        filters.push(`[${index + 1}:a]adelay=${Math.round(step.start) + 250}:all=1[a${index}]`);
    });
    const all = steps.map((_, index) => `[a${index}]`).join('');
    filters.push(
        `${all}amix=inputs=${steps.length}:normalize=0,loudnorm=I=-16:TP=-1.5:LRA=11,aresample=48000,apad[a]`,
    );
}
mkdirSync(folder, { recursive: true });
const target = join(folder, 'rule-studio-demo.webm');
args.push('-filter_complex', filters.join(';'), '-map', '[v]');
if (voiced) {
    args.push('-map', '[a]', '-c:a', 'libopus', '-b:a', '64k', '-ac', '1');
}
args.push(
    ...['-c:v', 'libvpx-vp9', '-crf', process.env.DEMO_CRF ?? '32', '-b:v', '0', '-g', '250'],
    ...['-deadline', 'good', '-cpu-used', '2', '-row-mt', '1'],
    ...['-t', (end / 1000).toFixed(3), '-map_metadata', '-1', target],
);

const { status, error } = spawnSync(process.env.FFMPEG ?? 'ffmpeg', args, {
    cwd: work,
    stdio: 'inherit',
});
if (status !== 0) {
    console.error(error ?? `ffmpeg ended with ${String(status)}`);
    process.exit(1);
}
console.log(
    `docs/demo/rule-studio-demo.webm: ${(end / 1000).toFixed(0)} s, ${(statSync(target).size / 1e6).toFixed(1)} MB, ${voiced ? 'with voice' : 'silent'}`,
);
