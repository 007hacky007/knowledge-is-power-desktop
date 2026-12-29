// Art-mode skinning helpers. Every function is a no-op without the app's art
// (assets.mode !== 'art'), so the neutral page is unchanged.

export const GOLD = '#ffca36';
export const HOLE = '#5a3a28';

export function isArt(ctx) {
  return !!(ctx && ctx.assets && ctx.assets.mode === 'art');
}

// The app's round arcade button: a dark hole, a gold glitter ring and a tinted face
// behind the button's own content (label, icon). `face` is the CSS tint of the face.
export function roundButton(ctx, btn, { face = '#ffffff', faceSprite = 'round_button_off', faceAtlas = 'versatile', gain = 2.4, hole = HOLE, ring = GOLD } = {}) {
  if (!isArt(ctx) || !btn) return false;
  const { h, assets } = ctx;
  const layers = h('span', { class: 'rb-layers', attrs: { 'aria-hidden': 'true' } },
    h('span', { class: 'rb-hole' }), h('span', { class: 'rb-ring' }), h('span', { class: 'rb-face' }));
  btn.insertBefore(layers, btn.firstChild);
  btn.classList.add('rb');
  const [holeEl, ringEl, faceEl] = layers.childNodes;
  assets.paint(holeEl, 'circle_550', { tint: hole, atlas: 'shared' });
  assets.paint(ringEl, 'circle_border', { tint: ring, atlas: 'glitter' });
  assets.paint(faceEl, faceSprite, { tint: face, atlas: faceAtlas, gain: faceAtlas === 'versatile' ? gain : 1 });
  return true;
}

// CSS pixels per canvas pixel of the app's 2492x1151 design (see css/landscape.css --u).
export function unit(win = globalThis) {
  const h = (win.innerHeight || 1151) / 1151;
  const w = (win.innerWidth || 2492) / 2492;
  return Math.min(h, w);
}

// The dark hole and the gold border sprites around an answer button, like the app's
// ButtonHoleSprite (942x686) and ButtonBorderSprite (906x650) around the 818x562 face.
export function answerFrame(ctx, row) {
  if (!isArt(ctx) || !row) return false;
  const u = unit();
  const { h, assets } = ctx;
  const hole = h('span', { class: 'ans-hole', attrs: { 'aria-hidden': 'true' } });
  const border = h('span', { class: 'ans-border', attrs: { 'aria-hidden': 'true' } });
  row.insertBefore(hole, row.firstChild);
  row.appendChild(border);
  row.classList.add('is-framed');
  assets.paint(hole, 'answer_hole', { slice: u * 0.3, tint: '#51473e', atlas: 'argb' });
  assets.paint(border, 'answer_border', { slice: u * 0.3, tint: GOLD, atlas: 'glitter' });
  return true;
}

// The glow around a picked answer (answer_border_glow, additive).
export function answerGlow(ctx, row, colour = '#ffed85') {
  if (!isArt(ctx) || !row) return false;
  const glow = ctx.h('span', { class: 'ans-glow', attrs: { 'aria-hidden': 'true' } });
  row.insertBefore(glow, row.firstChild);
  ctx.assets.paint(glow, 'answer_border_glow', { slice: unit() * 0.5, tint: colour, atlas: 'additive' });
  return true;
}

// A cream answer-style button (the 9-sliced answer_button sprites).
export function answerButton(ctx, btn, { on = false, tint = null } = {}) {
  if (!isArt(ctx) || !btn) return false;
  const name = on ? 'answer_button_on' : 'answer_button_off';
  btn.classList.add('art-answer');
  ctx.assets.paint(btn, name, { slice: unit() * 0.8, tint: tint || (on ? '#905100' : null), atlas: on ? 'versatile' : 'argb' });
  return true;
}

// Fill `el` (a span) with the app's sprite, untinted, stretched to the element.
export function spriteInto(ctx, el, name, atlas) {
  if (!isArt(ctx) || !el) return false;
  return ctx.assets.applySprite ? applyNamed(ctx.assets, el, name, atlas) : false;
}

function applyNamed(assets, el, name, atlas) {
  const s = assets.sprite(name, atlas);
  if (!s) return false;
  const pct = (v) => `${Math.round(v * 10000) / 10000}%`;
  el.style.backgroundImage = `url("${encodeURI(s.url)}")`;
  el.style.backgroundRepeat = 'no-repeat';
  el.style.backgroundSize = `${pct((s.sheetW / s.w) * 100)} ${pct((s.sheetH / s.h) * 100)}`;
  el.style.backgroundPosition = `${pct(s.sheetW === s.w ? 0 : (s.x / (s.sheetW - s.w)) * 100)} ${pct(s.sheetH === s.h ? 0 : (s.y / (s.sheetH - s.h)) * 100)}`;
  el.classList.add('sprite');
  return true;
}
