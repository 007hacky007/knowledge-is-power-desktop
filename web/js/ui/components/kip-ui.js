// DOM pieces shared by the Knowledge is Power screens (browser and fakedom).
// Everything goes through ctx.h and textContent.

import { tr } from './play-util.js';
import { avatarColour, rgb, inkOn, secondsLeft } from './kip-logic.js';
import { createResourceImage } from './resource-image.js';
import { cssUrl } from '../../assets/assets.js';

export const t = (ctx, key, ...args) => ctx.i18n.t(key, ...args);

export function avatarName(ctx, id) {
  return tr(ctx.i18n, 'port.avatar.' + id, id ? id.charAt(0) + id.slice(1).toLowerCase() : '');
}

// Round badge in the avatar's colour with its initial (neutral mode art).
export function avatarBadge(ctx, id, cls = '') {
  const { h } = ctx;
  const art = ctx.assets && ctx.assets.mode === 'art' && ctx.assets.avatar ? ctx.assets.avatar(id, cls.includes('figure') ? 'outline' : 'plain') : null;
  if (art) {
    // the app's character art: the whole figure, or just the head in a round badge
    const el = h('span', { class: `avatar-badge is-art ${cls}`.trim(), attrs: { 'aria-hidden': 'true' } });
    el.style.backgroundImage = cssUrl(art);
    return el;
  }
  const c = avatarColour(id);
  const name = avatarName(ctx, id);
  const el = h('span', { class: `avatar-badge ${cls}`.trim(), attrs: { 'aria-hidden': 'true' } },
    h('span', { class: 'avatar-initial', text: Array.from(name)[0] || '?' }));
  el.style.background = rgb(c);
  el.style.color = inkOn(c);
  return el;
}

// A player's round portrait: the resource image or the initial.
export function playerFace(ctx, { imageGuid, name }, cls = '') {
  const { h } = ctx;
  const initial = h('span', { class: 'face-initial', text: Array.from(String(name || '?'))[0] || '?' });
  const el = h('span', { class: `face ${cls}`.trim() }, initial);
  if (imageGuid && ctx.game && ctx.game.resources) {
    const img = createResourceImage(ctx, imageGuid, { cls: 'face-img' });
    el.appendChild(img.el || img);
  }
  return el;
}

const now = () => Date.now();

// Countdown bar with the seconds left. startedAt: ms (Date.now clock);
// without it the countdown starts at mount (demo mode).
export function createCountdown(ctx, { startedAt, duration, onEnd } = {}) {
  const { h } = ctx;
  const start = startedAt > 0 ? startedAt : now();
  const fill = h('span', { class: 'countdown-fill' });
  const num = h('span', { class: 'countdown-num' });
  const el = h('div', { class: 'countdown', testid: 'countdown', attrs: { role: 'timer' } }, h('span', { class: 'countdown-bar' }, fill), num);
  let timer = null;
  let ended = false;
  function tick() {
    const left = secondsLeft(start, duration, now());
    const share = duration > 0 ? left / duration : 0;
    fill.style.transform = `scaleX(${share.toFixed(3)})`;
    num.textContent = String(Math.ceil(left));
    el.classList.toggle('is-low', left <= 5);
    if (left <= 0 && !ended) {
      ended = true;
      stop();
      if (onEnd) onEnd();
    }
  }
  function stop() {
    if (timer !== null) globalThis.clearInterval(timer);
    timer = null;
  }
  el.hidden = !(duration > 0);
  if (duration > 0) {
    tick();
    timer = globalThis.setInterval(tick, 200);
  }
  return { el, stop };
}

// Big question text that shrinks for long questions.
export function questionText(ctx, text, cls = '') {
  const { h } = ctx;
  const n = Array.from(String(text || '')).length;
  const size = n > 140 ? 'q-xs' : n > 90 ? 'q-s' : n > 50 ? 'q-m' : 'q-l';
  return h('p', { class: `question game-text ${size} ${cls}`.trim(), testid: 'question', text: text || '' });
}
