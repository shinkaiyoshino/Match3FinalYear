#!/usr/bin/env node
/**
 * frame-jumps.mjs - finds things that change in ONE frame (pop in, vanish, snap, hard cut) in a game
 * or UI, whatever the engine. No dependencies: Node >= 22 (global fetch / WebSocket) and Chrome.
 *
 * Two sources of frames:
 *   --html <file|url>   play a web build (Cocos, Unity WebGL, Phaser, Pixi, Three, Godot web, plain DOM)
 *                       in headless Chrome in SLOW MOTION: a shim injected before the page's own
 *                       scripts runs every clock it can read (performance.now, Date.now, rAF
 *                       timestamps, setTimeout / setInterval) --slowmo times slower once recording
 *                       starts, so screenshots (100-300 ms each) land a frame or so of game time apart.
 *                       (CDP virtual time is not used: screenshots hang while it is paused.)
 *                       CSS animations / transitions run on the compositor and are NOT slowed: for a
 *                       DOM-only page record a video instead and use --frames.
 *   --frames <dir>      a folder of PNG frames in name order (Unity Recorder image sequence, an editor
 *                       capture, ffmpeg -i video.mp4 frames/%05d.png ...). Give --fps.
 *
 * Options (html mode):
 *   --size 390x844      CSS viewport (portrait phone by default)   --dpr 1
 *   --fps 30            least game-time spacing of frames (1/fps)  --seconds 10   (game time to record)
 *   --slowmo 8          how much slower the page runs while recording
 *   --warmup 4000       real ms to let the page load before recording starts
 *   --steps steps.json  actions on the virtual timeline: [{ "at": 1500, "tap": [0.5, 0.6] },
 *                       { "at": 3000, "eval": "window.someHook()" }, { "at": 5000, "key": "Space" }]
 *                       tap = fractions of the viewport (x, y from the top-left)
 *   --chrome <path>     Chrome / Edge executable (found on Windows, macOS, Linux by default)
 * Common:
 *   --out <dir>         report.json + one PNG per finding (the frame before | the frame, boxes in red)
 *   --block 12          analysis block in px     --high 38 --low 7  (mean RGB change per block, 0..255)
 *   --min-blocks 3      smallest cluster reported (smaller = particles, text cursor blinks...)
 *   --search 48         px around a block searched for its old / new look (motion, not a pop);
 *                       raise it for very fast motion (a full-screen swipe in a few frames)
 *   --keep-frames       also write every frame to <out>/frames
 *
 * A "jump" is a block that changes by more than --high between two frames while it was still (less
 * than --low) the frame before AND stays still the frame after: something appeared, vanished or
 * snapped with no in-between. Motion (a tween, a falling particle, a scrolling board) changes the
 * same block over several frames, or moves on, so it is not reported. Neighbouring jump blocks of a
 * frame are joined into one finding with its box. A frame where most of the screen jumps is a hard cut.
 *
 * Exit code: 0 = no findings, 3 = findings (report.json lists them), 1 = error.
 */
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import zlib from 'node:zlib';

// ------------------------------------------------------------------ args

const argv = process.argv.slice(2);
const opt = (name, def) => {
    const i = argv.indexOf(`--${name}`);
    if (i < 0) return def;
    const v = argv[i + 1];
    return v === undefined || v.startsWith('--') ? true : v;
};
const html = opt('html', null);
const framesDir = opt('frames', null);
if (!html && !framesDir) {
    console.error('usage: node frame-jumps.mjs (--html <file|url> | --frames <dir>) [--out dir] [--fps 30] [--seconds 10] [--steps steps.json] ...');
    process.exit(1);
}
const [VW, VH] = String(opt('size', '390x844')).split('x').map(Number);
const DPR = Number(opt('dpr', 1));
const FPS = Number(opt('fps', 30));
const SECONDS = Number(opt('seconds', 10));
const WARMUP = Number(opt('warmup', 4000));
const BLOCK = Number(opt('block', 12));
const HIGH = Number(opt('high', 38));
const LOW = Number(opt('low', 7));
const MIN_BLOCKS = Number(opt('min-blocks', 3));
const SLOWMO = Number(opt('slowmo', 8));
const SEARCH = Number(opt('search', 48));
const OUT = path.resolve(String(opt('out', 'frame-jumps-out')));
const KEEP = !!opt('keep-frames', false);
const STEPS = opt('steps', null) ? JSON.parse(fs.readFileSync(String(opt('steps')), 'utf8')) : [];
fs.mkdirSync(OUT, { recursive: true });
if (KEEP) fs.mkdirSync(path.join(OUT, 'frames'), { recursive: true });

// ------------------------------------------------------------------ png

const CRC = new Int32Array(256).map((_, n) => {
    let c = n;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    return c;
});
const crc32 = (buf) => {
    let c = -1;
    for (const b of buf) c = CRC[(c ^ b) & 0xff] ^ (c >>> 8);
    return (c ^ -1) >>> 0;
};

/** 8-bit, non-interlaced PNG (grey, grey+alpha, RGB, RGBA, palette) -> { width, height, rgb: Uint8Array }. */
function decodePng(buf) {
    let p = 8, width = 0, height = 0, depth = 0, type = 0, palette = null;
    const idat = [];
    while (p < buf.length) {
        const len = buf.readUInt32BE(p);
        const kind = buf.toString('latin1', p + 4, p + 8);
        const data = buf.subarray(p + 8, p + 8 + len);
        if (kind === 'IHDR') {
            width = data.readUInt32BE(0);
            height = data.readUInt32BE(4);
            depth = data[8];
            type = data[9];
            if (data[12]) throw new Error('interlaced PNG not supported');
        } else if (kind === 'PLTE') palette = data;
        else if (kind === 'IDAT') idat.push(data);
        else if (kind === 'IEND') break;
        p += 12 + len;
    }
    if (depth !== 8) throw new Error(`PNG bit depth ${depth} not supported`);
    const channels = { 0: 1, 2: 3, 3: 1, 4: 2, 6: 4 }[type];
    const raw = zlib.inflateSync(Buffer.concat(idat));
    const stride = width * channels;
    const px = new Uint8Array(height * stride);
    for (let y = 0; y < height; y++) {
        const f = raw[y * (stride + 1)];
        const src = y * (stride + 1) + 1;
        const row = y * stride;
        for (let x = 0; x < stride; x++) {
            const a = x >= channels ? px[row + x - channels] : 0;
            const b = y > 0 ? px[row - stride + x] : 0;
            const c = x >= channels && y > 0 ? px[row - stride + x - channels] : 0;
            let v = raw[src + x];
            if (f === 1) v += a;
            else if (f === 2) v += b;
            else if (f === 3) v += (a + b) >> 1;
            else if (f === 4) {
                const pa = Math.abs(b - c), pb = Math.abs(a - c), pc = Math.abs(a + b - 2 * c);
                v += pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
            }
            px[row + x] = v & 0xff;
        }
    }
    const rgb = new Uint8Array(width * height * 3);
    for (let i = 0; i < width * height; i++) {
        if (type === 3) rgb.set(palette.subarray(px[i] * 3, px[i] * 3 + 3), i * 3);
        else if (channels <= 2) rgb.fill(px[i * channels], i * 3, i * 3 + 3);
        else rgb.set(px.subarray(i * channels, i * channels + 3), i * 3);
    }
    return { width, height, rgb };
}

function encodePng(width, height, rgb) {
    const raw = Buffer.alloc(height * (width * 3 + 1));
    for (let y = 0; y < height; y++) Buffer.from(rgb.buffer, rgb.byteOffset + y * width * 3, width * 3).copy(raw, y * (width * 3 + 1) + 1);
    const chunk = (kind, data) => {
        const head = Buffer.alloc(8);
        head.writeUInt32BE(data.length, 0);
        head.write(kind, 4, 'latin1');
        const crc = Buffer.alloc(4);
        crc.writeUInt32BE(crc32(Buffer.concat([head.subarray(4), data])), 0);
        return Buffer.concat([head, data, crc]);
    };
    const ihdr = Buffer.alloc(13);
    ihdr.writeUInt32BE(width, 0);
    ihdr.writeUInt32BE(height, 4);
    ihdr[8] = 8;
    ihdr[9] = 2;
    return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
}

// ------------------------------------------------------------------ analysis

/** Mean RGB per BLOCK x BLOCK block. */
function blocks(img) {
    const bw = Math.ceil(img.width / BLOCK), bh = Math.ceil(img.height / BLOCK);
    const sum = new Float64Array(bw * bh * 3), n = new Float64Array(bw * bh);
    for (let y = 0; y < img.height; y++) {
        const by = Math.floor(y / BLOCK);
        for (let x = 0; x < img.width; x++) {
            const b = by * bw + Math.floor(x / BLOCK);
            const i = (y * img.width + x) * 3;
            sum[b * 3] += img.rgb[i];
            sum[b * 3 + 1] += img.rgb[i + 1];
            sum[b * 3 + 2] += img.rgb[i + 2];
            n[b]++;
        }
    }
    for (let b = 0; b < n.length; b++) for (let c = 0; c < 3; c++) sum[b * 3 + c] /= n[b];
    return { bw, bh, mean: sum };
}

function diff(a, b) {
    const d = new Float32Array(a.bw * a.bh);
    for (let i = 0; i < d.length; i++) d[i] = (Math.abs(a.mean[i * 3] - b.mean[i * 3]) + Math.abs(a.mean[i * 3 + 1] - b.mean[i * 3 + 1]) + Math.abs(a.mean[i * 3 + 2] - b.mean[i * 3 + 2])) / 3;
    return d;
}

/** Whether block i's colour in `a` is found within SEARCH px around it in `b` (another block, not itself). */
function nearby(a, i, b) {
    const r = Math.ceil(SEARCH / BLOCK);
    const x = i % a.bw, y = (i - x) / a.bw;
    for (let dy = -r; dy <= r; dy++) for (let dx = -r; dx <= r; dx++) {
        if (!dx && !dy) continue;
        const nx = x + dx, ny = y + dy;
        if (nx < 0 || ny < 0 || nx >= b.bw || ny >= b.bh) continue;
        const j = ny * b.bw + nx;
        const d = (Math.abs(a.mean[i * 3] - b.mean[j * 3]) + Math.abs(a.mean[i * 3 + 1] - b.mean[j * 3 + 1]) + Math.abs(a.mean[i * 3 + 2] - b.mean[j * 3 + 2])) / 3;
        if (d < LOW * 1.5) return true;
    }
    return false;
}

/** Connected groups of flagged blocks: [{ blocks, x0, y0, x1, y1 }] in block units. */
function clusters(flags, bw, bh) {
    const seen = new Uint8Array(flags.length);
    const out = [];
    for (let i = 0; i < flags.length; i++) {
        if (!flags[i] || seen[i]) continue;
        const stack = [i];
        seen[i] = 1;
        const c = { blocks: 0, x0: 1e9, y0: 1e9, x1: -1, y1: -1 };
        while (stack.length) {
            const j = stack.pop();
            const x = j % bw, y = (j - x) / bw;
            c.blocks++;
            c.x0 = Math.min(c.x0, x); c.y0 = Math.min(c.y0, y); c.x1 = Math.max(c.x1, x); c.y1 = Math.max(c.y1, y);
            for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
                const nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= bw || ny >= bh) continue;
                const k = ny * bw + nx;
                if (flags[k] && !seen[k]) { seen[k] = 1; stack.push(k); }
            }
        }
        out.push(c);
    }
    return out;
}

/** Frame t-1 | frame t side by side, finding boxes drawn in red on both. */
function evidence(prev, cur, boxes) {
    const W = cur.width, H = cur.height;
    const rgb = new Uint8Array((W * 2 + 8) * H * 3).fill(255);
    const put = (img, ox) => { for (let y = 0; y < H; y++) rgb.set(img.rgb.subarray(y * W * 3, (y + 1) * W * 3), (y * (W * 2 + 8) + ox) * 3); };
    put(prev, 0);
    put(cur, W + 8);
    for (const ox of [0, W + 8]) for (const b of boxes) {
        const x0 = b.x0 * BLOCK, y0 = b.y0 * BLOCK, x1 = Math.min(W - 1, (b.x1 + 1) * BLOCK), y1 = Math.min(H - 1, (b.y1 + 1) * BLOCK);
        for (let t = 0; t < 2; t++) {
            for (let x = x0; x <= x1; x++) for (const y of [y0 + t, y1 - t]) rgb.set([255, 0, 0], (y * (W * 2 + 8) + ox + x) * 3);
            for (let y = y0; y <= y1; y++) for (const x of [x0 + t, x1 - t]) rgb.set([255, 0, 0], (y * (W * 2 + 8) + ox + x) * 3);
        }
    }
    return encodePng(W * 2 + 8, H, rgb);
}

// ------------------------------------------------------------------ capture

async function* framesFromDir(dir) {
    const files = fs.readdirSync(dir).filter((f) => /\.png$/i.test(f)).sort();
    let i = 0;
    for (const f of files) yield { img: decodePng(fs.readFileSync(path.join(dir, f))), time: (i++ * 1000) / FPS };
}

/**
 * Slow-motion clock for the page: until __fjStart(k) it runs at normal speed (so the page loads as
 * usual), then every clock the page can read runs k times slower, continuously (no jump at the
 * switch). Screenshots taken in real time are then a few game milliseconds apart.
 */
const SLOWMO_SHIM = `(() => {
  const pNow = performance.now.bind(performance), dNow = Date.now.bind(Date);
  const p0 = pNow(), d0 = dNow();
  let k = 1, baseReal = p0, baseGame = p0, started = -1;
  const game = () => baseGame + (pNow() - baseReal) / k;
  performance.now = game;
  Date.now = () => Math.round(d0 + (game() - p0));
  const raf = window.requestAnimationFrame.bind(window);
  window.requestAnimationFrame = (cb) => raf(() => cb(game()));
  const st = window.setTimeout.bind(window), si = window.setInterval.bind(window);
  window.setTimeout = (f, d, ...a) => st(f, (+d || 0) * k, ...a);
  window.setInterval = (f, d, ...a) => si(f, (+d || 0) * k, ...a);
  window.__fjStart = (slow) => { baseGame = game(); baseReal = pNow(); k = slow; started = baseGame; };
  window.__fjNow = () => (started < 0 ? 0 : game() - started);
})();`;

function findChrome() {
    const own = opt('chrome', null);
    const list = own ? [own] : [
        'C:/Program Files/Google/Chrome/Application/chrome.exe',
        'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe',
        'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
        '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
        '/usr/bin/google-chrome', '/usr/bin/chromium', '/usr/bin/chromium-browser',
    ];
    const hit = list.find((p) => fs.existsSync(p));
    if (!hit) throw new Error('Chrome not found: pass --chrome <path>');
    return hit;
}

async function* framesFromHtml(target) {
    const url = /^https?:|^file:/.test(target) ? target : 'file:///' + path.resolve(target).split(path.sep).join('/');
    const port = 9400 + Math.floor(Math.random() * 400);
    const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'frame-jumps-'));
    const chrome = spawn(findChrome(), ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${prof}`,
        '--autoplay-policy=no-user-gesture-required', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--mute-audio', 'about:blank'], { stdio: 'ignore' });
    const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
    try {
        let tabs;
        for (let i = 0; i < 60 && !tabs; i++) { try { tabs = await (await fetch(`http://127.0.0.1:${port}/json`)).json(); } catch { await sleep(250); } }
        const ws = new WebSocket(tabs.find((t) => t.type === 'page').webSocketDebuggerUrl);
        await new Promise((r) => ws.addEventListener('open', r));
        let id = 0;
        const pending = new Map(), waiters = [];
        ws.addEventListener('message', (m) => {
            const d = JSON.parse(m.data);
            if (d.id && pending.has(d.id)) { pending.get(d.id)(d); pending.delete(d.id); }
            else if (d.method) for (const w of waiters.splice(0)) w(d);
        });
        const send = (method, params = {}) => new Promise((r) => { const i = ++id; pending.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
        const event = (name) => new Promise((r) => { const check = (d) => (d.method === name ? r(d) : waiters.push(check)); waiters.push(check); });
        await send('Emulation.setDeviceMetricsOverride', { width: VW, height: VH, deviceScaleFactor: DPR, mobile: true });
        await send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 1 });
        await send('Page.enable');
        // The page's clocks (performance.now, Date.now, rAF timestamps, timers) run through this shim,
        // installed before any page script, so recording can slow the whole page down.
        await send('Page.addScriptToEvaluateOnNewDocument', { source: SLOWMO_SHIM });
        await send('Page.navigate', { url });
        await sleep(WARMUP);
        const steps = [...STEPS].sort((a, b) => a.at - b.at);
        const gameTime = async () => (await send('Runtime.evaluate', { expression: 'window.__fjNow ? window.__fjNow() : -1', returnByValue: true })).result?.result?.value ?? -1;
        await send('Runtime.evaluate', { expression: `window.__fjStart && window.__fjStart(${SLOWMO})` });
        let last = -Infinity;
        for (let f = 0; ; f++) {
            const now = await gameTime();
            if (now < 0) throw new Error('the slow-motion clock did not install (page blocks injected scripts?)');
            if (now > SECONDS * 1000) break;
            // Keep frames at least a frame of game time apart (screenshots can come faster than that).
            if (now - last < 1000 / FPS) { await sleep(5); f--; continue; }
            last = now;
            while (steps.length && steps[0].at <= now) {
                const s = steps.shift();
                if (s.tap) {
                    const pt = { x: s.tap[0] * VW, y: s.tap[1] * VH };
                    await send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [pt] });
                    await send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
                }
                if (s.key) {
                    await send('Input.dispatchKeyEvent', { type: 'keyDown', key: s.key, code: s.key });
                    await send('Input.dispatchKeyEvent', { type: 'keyUp', key: s.key, code: s.key });
                }
                if (s.eval) await send('Runtime.evaluate', { expression: s.eval, awaitPromise: true });
            }
            const shot = await send('Page.captureScreenshot', { format: 'png' });
            const buf = Buffer.from(shot.result.data, 'base64');
            if (KEEP) fs.writeFileSync(path.join(OUT, 'frames', `${String(f).padStart(5, '0')}.png`), buf);
            yield { img: decodePng(buf), time: now };
        }
        ws.close();
    } finally {
        chrome.kill();
    }
}

// ------------------------------------------------------------------ main

const source = html ? framesFromHtml(String(html)) : framesFromDir(String(framesDir));
const findings = [];
// Last three frames (images and blocks) and the diffs into the last three: diffs[k] = change from frame k-1 to k.
const imgs = [], blks = [], diffs = [], times = [];
let index = -1;
for await (const frame of source) {
    index++;
    const img = frame.img;
    times.push(frame.time);
    const b = blocks(img);
    diffs.push(blks.length ? diff(blks[blks.length - 1], b) : null);
    imgs.push(img);
    blks.push(b);
    if (imgs.length > 3) { imgs.shift(); blks.shift(); diffs.shift(); }
    if (diffs.length < 3 || !diffs[0]) continue;
    // Frame t = index - 1: still before it (diffs[0]), a big change into it (diffs[1]), still after (diffs[2]).
    const [before, into, after] = diffs;
    const t = index - 1;
    const flags = new Uint8Array(into.length);
    let count = 0;
    for (let i = 0; i < into.length; i++) {
        if (!(into[i] > HIGH && before[i] < LOW && after[i] < LOW)) continue;
        // Motion, not a pop: the block's new look was already close by the frame before, and its old
        // look is still close by now (a sliding board, a fast car: each block flips once as it passes).
        // Near the frame edge half the neighbourhood is off screen (things slide in and out there),
        // so one of the two is enough.
        const r = Math.ceil(SEARCH / BLOCK), bx = i % b.bw, by = (i - bx) / b.bw;
        const edge = bx < r || by < r || bx >= b.bw - r || by >= b.bh - r;
        const cameFrom = nearby(blks[1], i, blks[0]), wentTo = nearby(blks[0], i, blks[1]);
        if (edge ? cameFrom || wentTo : cameFrom && wentTo) continue;
        flags[i] = 1;
        count++;
    }
    if (!count) continue;
    const share = count / into.length;
    const groups = clusters(flags, b.bw, b.bh).filter((c) => c.blocks >= MIN_BLOCKS);
    if (!groups.length) continue;
    const file = `jump-${String(t).padStart(5, '0')}.png`;
    fs.writeFileSync(path.join(OUT, file), evidence(imgs[0], imgs[1], groups));
    const kind = share > 0.35 ? 'hard-cut' : 'pop';
    const boxes = groups.map((g) => ({ x: g.x0 * BLOCK, y: g.y0 * BLOCK, w: (g.x1 - g.x0 + 1) * BLOCK, h: (g.y1 - g.y0 + 1) * BLOCK, blocks: g.blocks }));
    const timeMs = Math.round(times[t]);
    findings.push({ frame: t, timeMs, kind, screenShare: +share.toFixed(3), boxes, evidence: file });
    console.log(`frame ${t} (${timeMs} ms): ${kind} ${boxes.map((x) => `[${x.x},${x.y} ${x.w}x${x.h}]`).join(' ')}`);
}

const report = { source: html ?? framesDir, fps: FPS, frames: index + 1, viewport: html ? `${VW}x${VH}@${DPR}` : null, thresholds: { block: BLOCK, high: HIGH, low: LOW, minBlocks: MIN_BLOCKS }, findings };
fs.writeFileSync(path.join(OUT, 'report.json'), JSON.stringify(report, null, 2));
console.log(`${index + 1} frames, ${findings.length} finding(s) -> ${path.join(OUT, 'report.json')}`);
process.exit(findings.length ? 3 : 0);
