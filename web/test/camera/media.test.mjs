import test from 'node:test';
import assert from 'node:assert/strict';
import { createMedia } from '../../js/camera/media.js';
import { createPortraitRenderer } from '../../js/camera/portrait.js';

function fakeDocument() {
  return {
    body: { appendChild() {} },
    createElement(tag) {
      const ops = [];
      const ctx = new Proxy({}, {
        get(t, k) {
          if (k in t) return t[k];
          if (k === 'createRadialGradient') return () => ({ addColorStop() {} });
          return (...a) => { ops.push([k, ...a]); };
        },
        set(t, k, v) { t[k] = v; return true; },
      });
      return {
        tag, ops, width: 0, height: 0, style: {},
        setAttribute() {}, addEventListener() {}, removeEventListener() {},
        getContext: (type) => (type === '2d' ? ctx : null),
        toBlob(cb, type, q) { cb(new Blob([new Uint8Array([0xff, 0xd8, Math.round(q * 100)])], { type })); },
        async play() {},
      };
    },
  };
}

test('createMedia: camera and a square selfie renderer', async () => {
  const media = createMedia({ document: fakeDocument(), mediaDevices: null });
  assert.equal(typeof media.camera.start, 'function');
  assert.equal(media.camera.supported, false);
  const r = media.createRenderer({ avatarId: 'GOFF' });
  assert.equal(r.canvas.width, 512);
  assert.equal(r.canvas.height, 512);
  await assert.rejects(r.capture(), /no camera frame/);
  r.destroy();
});

test('portrait renderer: square mirrored crop, decorate hook on screen and in the capture', async () => {
  const doc = fakeDocument();
  const calls = [];
  const r = createPortraitRenderer({
    document: doc, raf: null, avatarId: 'SPACEMAN',
    decorate: (ctx, size, info) => calls.push([size, info]),
    encode: async () => ({ jpeg: new Uint8Array([0xff, 0xd8]), quality: 0.8 }),
  });
  const video = { readyState: 4, videoWidth: 640, videoHeight: 480 };
  r.attach({ active: true, video, facing: 'user' });
  assert.equal(r.render(), true);
  const out = await r.capture();
  assert.deepEqual([...out.jpeg], [0xff, 0xd8]);
  assert.deepEqual(calls, [
    [512, { avatarId: 'SPACEMAN', mirrored: true, capture: false }],
    [512, { avatarId: 'SPACEMAN', mirrored: true, capture: true }],
  ]);
  const draw = r.canvas.ops.find((o) => o[0] === 'drawImage');
  assert.deepEqual(draw.slice(2), [80, 0, 480, 480, 0, 0, 512, 512]);
  r.setDecorator(null);
  r.render();
  assert.equal(calls.length, 2);
});

test('placeholderPortrait returns a 512x512 JPEG', async () => {
  const doc = fakeDocument();
  let made = null;
  const orig = doc.createElement;
  doc.createElement = (tag) => { made = orig(tag); return made; };
  const media = createMedia({ document: doc, mediaDevices: null });
  const jpeg = await media.placeholderPortrait('Kim');
  assert.ok(jpeg instanceof Uint8Array);
  assert.deepEqual([...jpeg], [0xff, 0xd8, 80]);
  assert.equal(made.width, 512);
  assert.equal(made.height, 512);
  assert.ok(made.ops.some((o) => o[0] === 'fillText' && o[1] === 'K'));
});

test('encodeJpeg applies the rule to a canvas', async () => {
  const media = createMedia({ document: fakeDocument(), mediaDevices: null });
  const r = await media.encodeJpeg(fakeDocument().createElement('canvas'));
  assert.equal(r.quality, 0.8);
});

test('photoPortrait: a photo from the camera app becomes the square portrait', async () => {
  const doc = fakeDocument();
  const made = [];
  const create = doc.createElement;
  doc.createElement = (tag) => {
    const el = tag === 'img' ? { naturalWidth: 3000, naturalHeight: 4000, async decode() {} } : create(tag);
    made.push([tag, el]);
    return el;
  };
  const media = createMedia({ document: doc, mediaDevices: null });
  const jpeg = await media.photoPortrait(new Blob([new Uint8Array([1])], { type: 'image/jpeg' }));
  assert.deepEqual([...jpeg.slice(0, 2)], [0xff, 0xd8]);
  const canvas = made.find(([tag]) => tag === 'canvas')[1];
  assert.equal(canvas.width, 512);
  assert.deepEqual(canvas.ops.find((o) => o[0] === 'drawImage').slice(2), [0, 500, 3000, 3000, 0, 0, 512, 512]);
});
