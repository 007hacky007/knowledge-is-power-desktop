// The small https camera page (live.html), opened by the game's phone page
// (camera/live-window.js): shows the live camera with the character's mask and
// hands the plain photo back to the window that opened it.

import { createCamera } from './camera/camera.js';
import { createPortraitRenderer } from './camera/portrait.js';
import { createMask, warmFaceFinder } from './camera/mask.js';
import { READY, MASK, PHOTO, isGamePage } from './camera/live-window.js';

const view = document.getElementById('view');
const note = document.getElementById('note');
const shutter = document.getElementById('shutter');
let texts = {};
let mask = null;
let opener = null; // origin of the page that sent the mask

const say = (key, fallback) => { note.textContent = key ? texts[key] || fallback : ''; };

warmFaceFinder().catch(() => {});
const camera = createCamera({});
const renderer = createPortraitRenderer({ document, decorate: (ctx) => { if (mask) mask.decorate(ctx); } });
renderer.attach(camera);
renderer.canvas.id = 'view';
view.replaceWith(renderer.canvas);

window.addEventListener('message', async (ev) => {
  if (!window.opener || ev.source !== window.opener || !ev.data || ev.data.type !== MASK || opener) return;
  if (!isGamePage(ev.origin, location.origin)) return;
  opener = ev.origin;
  say('');
  texts = ev.data.texts || {};
  if (/^rgb\([\d, ]+\)$/.test(ev.data.colour || '')) document.documentElement.style.setProperty('--colour', ev.data.colour);
  if (ev.data.lang) document.documentElement.lang = ev.data.lang;
  startCamera();
  if (!ev.data.parts) return;
  say('loading', 'Putting on your mask...');
  try { mask = await createMask(ev.data.parts); } catch { /* the plain camera still works */ }
  say('');
});

// Only once the game's page has answered.
function startCamera() {
  camera.start('user').then(() => {
    renderer.start();
    shutter.disabled = false;
  }).catch((e) => { say(e && e.name === 'NotAllowedError' ? 'denied' : 'failed', 'The camera is not available. Close this page to go back'); });
}

shutter.addEventListener('click', async () => {
  if (!opener || !renderer.render()) return;
  shutter.disabled = true;
  renderer.stop();
  const plain = mask ? mask.plain : renderer.canvas;
  const photo = await new Promise((resolve) => plain.toBlob(resolve, 'image/jpeg', 0.92));
  window.opener.postMessage({ type: PHOTO, photo }, opener);
  camera.stopNow();
  setTimeout(() => window.close(), 300);
});

note.textContent = 'Open this page from the game';
if (window.opener) window.opener.postMessage({ type: READY }, '*'); // carries nothing: the answer decides who gets the photo
