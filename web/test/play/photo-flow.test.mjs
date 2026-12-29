import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createPhotoFlow } from '../../js/ui/components/photo-flow.js';

function fakeActions() {
  const calls = [];
  return { calls, profilePhoto: (...args) => { calls.push(['profilePhoto', ...args]); } };
}

const JPEG = new Uint8Array([0xff, 0xd8, 0xff, 0xd9]);

function capturer() {
  let n = 0;
  const fn = async () => { n += 1; return { jpeg: JPEG, quality: 0.8 }; };
  fn.count = () => n;
  return fn;
}

test('selfie: shutter, then use calls profilePhoto', async () => {
  const actions = fakeActions();
  const flow = createPhotoFlow({ actions, capture: capturer() });
  assert.equal(await flow.shutter(), true);
  assert.equal(flow.use(), true);
  assert.deepEqual(actions.calls, [['profilePhoto', { jpeg: JPEG }]]);
});

test('shutter is ignored unless live; use and retake are ignored unless captured', async () => {
  const actions = fakeActions();
  const flow = createPhotoFlow({ actions, capture: capturer() });
  assert.equal(flow.use(), false);
  assert.equal(flow.retake(), false);
  const p = flow.shutter();
  assert.equal(await flow.shutter(), false, 'second press while capturing');
  await p;
  assert.equal(await flow.shutter(), false, 'press while captured');
  assert.deepEqual(actions.calls, []);
});

test('a failing or empty capture returns to live and reports the error', async () => {
  const errors = [];
  const flow = createPhotoFlow({ actions: fakeActions(), capture: async () => { throw new Error('boom'); }, onError: (e) => errors.push(e.message) });
  assert.equal(await flow.shutter(), false);
  assert.equal(flow.state, 'live');
  assert.deepEqual(errors, ['boom']);
  const f2 = createPhotoFlow({ actions: fakeActions(), capture: async () => ({ jpeg: null }) });
  assert.equal(await f2.shutter(), false);
  assert.equal(f2.state, 'live');
});

test('no camera: the placeholder can be used; retake goes back to no-camera', async () => {
  const actions = fakeActions();
  const flow = createPhotoFlow({ actions, capture: capturer() });
  flow.noCamera();
  assert.equal(flow.state, 'nocamera');
  assert.equal(await flow.shutter(), false);
  assert.equal(flow.usePlaceholder(JPEG), true);
  assert.equal(flow.placeholder, true);
  flow.retake();
  assert.equal(flow.state, 'nocamera');
  flow.usePlaceholder(JPEG);
  flow.use();
  assert.deepEqual(actions.calls, [['profilePhoto', { jpeg: JPEG }]]);
});

test('controls reflect the state', async () => {
  const flow = createPhotoFlow({ actions: fakeActions(), capture: capturer() });
  assert.deepEqual(flow.controls(), { shutter: true, flip: true, retake: false, use: false, noCamera: false });
  await flow.shutter();
  assert.deepEqual(flow.controls(), { shutter: false, flip: false, retake: true, use: true, noCamera: false });
  flow.use();
  assert.deepEqual(flow.controls(), { shutter: false, flip: false, retake: false, use: false, noCamera: false });
});

test('destroyed flow ignores late captures and actions; listeners fire on transitions', async () => {
  const actions = fakeActions();
  let resolve;
  const flow = createPhotoFlow({ actions, capture: () => new Promise((r) => { resolve = r; }) });
  const p = flow.shutter();
  flow.destroy();
  resolve({ jpeg: JPEG });
  assert.equal(await p, false);
  assert.equal(flow.use(), false);
  assert.deepEqual(actions.calls, []);

  const f2 = createPhotoFlow({ actions: fakeActions(), capture: capturer() });
  const states = [];
  const off = f2.on((s) => states.push(s));
  await f2.shutter();
  f2.retake();
  off();
  f2.noCamera();
  assert.deepEqual(states, ['capturing', 'captured', 'live']);
});
