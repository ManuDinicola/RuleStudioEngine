// The drawing vocabulary of the slides. A slide is a list of plain elements on a 13.333 x 7.5 inch page;
// render.mjs turns the same list into PowerPoint shapes and into the pictures of the video.
// `step` is the narration step at which an element appears in the video (PowerPoint shows everything).

export const color = {
    night: '0B1220',
    panel: '16213A',
    ink: '0F172A',
    slate: '475569',
    mist: 'F1F5F9',
    white: 'FFFFFF',
    emerald: '047857',
    mint: '34D399',
    violet: '7C3AED',
    sky: '0369A1',
    amber: 'B45309',
    red: 'BE123C',
    line: 'CBD5E1',
    soft: '94A3B8',
};

// Pale backgrounds that go with the strong colours.
export const tint = { emerald: 'ECFDF5', violet: 'F5F3FF', sky: 'F0F9FF', amber: 'FFFBEB', red: 'FFF1F2' };

export const box = (x, y, w, h, options = {}) => ({ type: 'box', x, y, w, h, ...options });

export const text = (x, y, w, h, content, options = {}) => ({ type: 'text', x, y, w, h, content, ...options });

export const line = (x1, y1, x2, y2, options = {}) => ({ type: 'line', x1, y1, x2, y2, ...options });

export const image = (x, y, w, h, name, options = {}) => ({ type: 'image', x, y, w, h, name, ...options });

/** A box with centred text in it. */
export const chip = (x, y, w, h, label, { fill, ink = color.white, size = 14, step, line: edge, r = 0.12, mono } = {}) => [
    box(x, y, w, h, { fill, line: edge, r, step }),
    text(x, y, w, h, label, { color: ink, size, bold: true, align: 'center', valign: 'middle', step, mono }),
];

/** A card: a number or short mark in a circle, a heading and a few lines. */
export const card = (x, y, w, h, { mark, title, body, accent, fill = color.mist, step, dark = false }) => [
    box(x, y, w, h, { fill, r: 0.14, step, shadow: true }),
    box(x + 0.25, y + 0.25, 0.55, 0.55, { fill: accent, ellipse: true, step }),
    text(x + 0.25, y + 0.25, 0.55, 0.55, mark, {
        color: color.white, size: 15, bold: true, align: 'center', valign: 'middle', step,
    }),
    text(x + 0.25, y + 0.98, w - 0.5, 0.45, title, {
        color: dark ? color.white : color.ink, size: 19, bold: true, step,
    }),
    text(x + 0.25, y + 1.48, w - 0.5, h - 1.65, body, { color: dark ? color.line : color.slate, size: 14, step }),
];

/** Code on a dark panel. Comments, strings and a few keywords get their own colours. */
export const code = (x, y, w, h, source, { size = 14, step, title } = {}) => {
    const keywords =
        /("(?:[^"\\]|\\.)*"(?=\s*:))|("(?:[^"\\]|\\.)*")|(\/\/.*$|#.*$)|\b(public|sealed|record|class|required|get|init|namespace|using|true|false|int|bool|string|decimal|new|curl)\b/g;
    const runs = [];
    source.split('\n').forEach((row, index, rows) => {
        let from = 0;
        const parts = [];
        for (const match of row.matchAll(keywords)) {
            if (match.index > from) parts.push({ t: row.slice(from, match.index), color: 'E2E8F0' });
            const kind = match[1] ? '93C5FD' : match[2] ? '86EFAC' : match[3] ? '94A3B8' : 'C4B5FD';
            parts.push({ t: match[0], color: kind });
            from = match.index + match[0].length;
        }
        if (from < row.length || parts.length === 0) parts.push({ t: row.slice(from) || ' ', color: 'E2E8F0' });
        parts.at(-1).br = index < rows.length - 1;
        runs.push(...parts);
    });
    const top = title ? 0.5 : 0.2;
    return [
        box(x, y, w, h, { fill: color.night, r: 0.12, step, shadow: true }),
        ...(title ? [text(x + 0.25, y + 0.14, w - 0.5, 0.3, title, { color: color.mint, size: 12, bold: true, step })] : []),
        text(x + 0.25, y + top, w - 0.4, h - top - 0.1, runs, { size, mono: true, step }),
    ];
};
