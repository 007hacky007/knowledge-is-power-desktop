import test from 'node:test';
import assert from 'node:assert/strict';
import { HEAD_POINTS, defaultPoints, fitHead, moveAdjust, paintOffsets, paintWeights, similarity } from '../../js/camera/mask-fit.js';
import { MASK, PHOTO, READY, isGamePage, takeLivePhoto } from '../../js/camera/live-window.js';
import { createPhotoFlow } from '../../js/ui/components/photo-flow.js';

// a made-up head: every named point somewhere on an egg
const head = Object.fromEntries(Object.keys(HEAD_POINTS).map((n, i) => {
  const a = i * 2.4;
  const y = 0.3 - i / 34;
  const r = 0.4 * Math.sqrt(Math.max(0.05, 1 - (y + 0.2) ** 2));
  return [n, [r * Math.sin(a), y, 0.2 * Math.cos(a)]];
}));
const near = (a, b, eps = 1e-3) => a.forEach((x, i) => assert.ok(Math.abs(x - b[i]) < eps, `${a} != ${b}`));

test('similarity finds turn, size and place again', () => {
  const c = Math.cos(0.5);
  const s = Math.sin(0.5);
  const from = Object.values(head);
  const to = from.map(([x, y, z]) => [2 * (c * x - s * y) + 0.1, 2 * (s * x + c * y) - 0.2, 2 * z + 0.3]);
  const r = similarity(from, to);
  near([r.scale, ...r.t], [2, 0.1, -0.2, 0.3]);
  near(r.r, [c, -s, 0, s, c, 0, 0, 0, 1]);
});

test('the head lands on the face: its origin projects to where the face is', () => {
  const fit = fitHead(defaultPoints(head, 0.8), head);
  const m = fit.matrix;
  const tan = Math.tan(Math.PI / 8);
  near([m[12] / -m[14] / tan, m[13] / -m[14] / tan], [0, 0.16]);
  near([m[0] / -m[14] / tan], [0.8]); // one unit is 0.8 half pictures, as in the points
  near(fit.moved.Nose_Tip, [0, 0, 0]);
});

test('a mask moved by hand moves, grows and turns', () => {
  const pts = defaultPoints(head);
  const a = fitHead(pts, head).matrix;
  const b = fitHead(pts, head, { x: 0.2, y: -0.1, scale: 2, turn: Math.PI / 2 }).matrix;
  assert.ok(b[12] > a[12] && b[13] < a[13]);
  near([b[1] / a[0], b[0]], [2, 0]);
});

test('no usable face gives no fit', () => {
  assert.equal(fitHead([], head), null);
  assert.equal(fitHead(defaultPoints(head), {}), null);
});

test('face paint follows the points around it', () => {
  const pts = defaultPoints(head);
  const [mx, my, mz] = head.Mouth_Left;
  const verts = new Float32Array([mx, my, mz, 0, 0, 1, 0, 0]);
  const weights = paintWeights(verts, head);
  near([weights[0].reduce((s, w) => s + w[1], 0)], [1]);
  pts[HEAD_POINTS.Mouth_Left].x += 0.05;
  const out = paintOffsets(verts, weights, fitHead(pts, head));
  assert.ok(out[0] - mx > 0.1, `moved by ${out[0] - mx}`);
  near([verts[0]], [mx]);
});

test('fingers: one drags, two also resize and turn, within limits', () => {
  const start = { x: 0, y: 0, scale: 1, turn: 0 };
  near(Object.values(moveAdjust(start, [[0, 0]], [[0.3, -0.2]])), [0.3, -0.2, 1, 0]);
  const two = moveAdjust(start, [[-0.2, 0], [0.2, 0]], [[0, -0.4], [0, 0.4]]);
  near([two.scale, two.turn], [2, Math.PI / 2]);
  assert.equal(moveAdjust(start, [[-0.1, 0], [0.1, 0]], [[-1, 0], [1, 0]]).scale, 3);
});

function fakeWindow() {
  const listeners = new Set();
  const child = { closed: false, got: [], postMessage(m, origin) { this.got.push([m, origin]); }, close() { this.closed = true; } };
  return {
    child, Blob, tick: null, opened: null,
    open(url) { this.opened = url; return child; },
    addEventListener(t, f) { listeners.add(f); },
    removeEventListener(t, f) { listeners.delete(f); },
    setInterval(f) { this.tick = f; return 1; },
    clearInterval() {},
    setTimeout() {},
    message(m) { for (const f of [...listeners]) f(m); },
    listeners,
  };
}

test('camera window: gets the mask, only its own photo is taken', async () => {
  const win = fakeWindow();
  const p = takeLivePhoto('https://example.org/camera/live.html', Promise.resolve({ colour: 'rgb(1, 2, 3)' }), { window: win });
  const photo = new Blob(['x']);
  win.message({ source: {}, origin: 'https://example.org', data: { type: PHOTO, photo: new Blob(['other window']) } });
  win.message({ source: win.child, origin: 'https://evil.example', data: { type: READY } });
  win.message({ source: win.child, origin: 'https://example.org', data: { type: READY } });
  await new Promise((r) => { setTimeout(r); });
  assert.deepEqual(win.child.got, [[{ type: MASK, colour: 'rgb(1, 2, 3)' }, 'https://example.org']]);
  win.message({ source: win.child, origin: 'https://example.org', data: { type: PHOTO, photo } });
  assert.equal(await p, photo);
  assert.equal(win.listeners.size, 0);
});

test('camera page: only the game page on the local network gets a photo', () => {
  const own = 'https://example.org';
  for (const ok of [own, 'http://192.168.1.20:8777', 'http://10.0.0.5:8777', 'http://172.16.3.4', 'http://127.0.0.1:1', 'http://localhost:8901', 'http://169.254.3.4']) assert.equal(isGamePage(ok, own), true, ok);
  for (const no of ['https://evil.example', 'http://192.168.1.20.evil.example', 'http://172.32.0.1', 'http://8.8.8.8', 'http://192.169.1.1', 'http://localhost.evil.example', 'http://evil.localhost', 'null', '']) assert.equal(isGamePage(no, own), false, no);
});

test('camera window: closed without a photo, or blocked', async () => {
  const win = fakeWindow();
  const p = takeLivePhoto('https://example.org/live.html', null, { window: win });
  win.child.closed = true;
  win.tick();
  assert.equal(await p, null);
  await assert.rejects(takeLivePhoto('https://example.org/', null, { window: { open: () => null } }), /blocked/);
});

test('photo flow: a moved mask replaces the photo that is sent', async () => {
  const sent = [];
  const flow = createPhotoFlow({ actions: { profilePhoto: (p) => sent.push([...p.jpeg]) }, capture: async () => ({ jpeg: new Uint8Array([1]) }) });
  assert.equal(flow.replaceStill(new Uint8Array([9])), false);
  await flow.shutter();
  assert.equal(flow.replaceStill(new Uint8Array([2])), true);
  flow.use();
  assert.deepEqual(sent, [[2]]);
});
