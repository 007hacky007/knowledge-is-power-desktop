// Pure helpers for the Knowledge is Power screens (no DOM, imports in Node):
// avatar and power play metadata, colours, countdowns, the obstacle layout
// and bookkeeping of the trivia effects, and the linking window.

import { POWER, AVATARS } from '../../net/messages.js';

// Our own neutral colours per avatar (no app art).
export const AVATAR_COLOURS = Object.freeze({
  COWGIRL: [232, 142, 58],
  GOFF: [124, 92, 196],
  HOTDOGMAN: [222, 70, 62],
  LOVER: [236, 98, 160],
  MOUNTAINEER: [64, 160, 92],
  SCIENTIST: [56, 172, 200],
  SPACEMAN: [86, 118, 230],
  MAGICIAN: [196, 160, 40],
});

export function avatarColour(id) {
  return AVATAR_COLOURS[id] || [128, 128, 128];
}

export function avatarIds() {
  return AVATARS.slice();
}

export function rgb(c, alpha) {
  if (!Array.isArray(c) || c.length < 3) return '';
  const [r, g, b] = c.map((v) => Math.max(0, Math.min(255, Math.round(Number(v) || 0))));
  return alpha === undefined ? `rgb(${r}, ${g}, ${b})` : `rgba(${r}, ${g}, ${b}, ${alpha})`;
}

// Relative luminance (sRGB), 0..1.
export function luminance(c) {
  const lin = (v) => {
    const s = v / 255;
    return s <= 0.03928 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * lin(c[0]) + 0.7152 * lin(c[1]) + 0.0722 * lin(c[2]);
}

// Dark or white ink for text on colour c.
export function inkOn(c) {
  return luminance(c) > 0.35 ? '#15171f' : '#ffffff';
}

export function mix(a, b, t) {
  return [0, 1, 2].map((i) => Math.round(a[i] + (b[i] - a[i]) * t));
}

const BASE_BG = [18, 20, 28];

// CSS variables for a ServerColourMessage theme (null: none, keep defaults).
export function themeVars(theme) {
  if (!theme) return null;
  return {
    '--bg': rgb(mix(BASE_BG, theme.background, 0.28)),
    '--bg-2': rgb(mix(BASE_BG, theme.primary, 0.22)),
    '--accent': rgb(theme.primary),
    '--accent-fg': inkOn(theme.primary),
    '--accent-2': rgb(theme.secondary),
  };
}

// Power play names and descriptions (app keys, our fallbacks in en.js).
const POWER_KEYS = {
  [POWER.Bet]: ['PowerPlayName_Bet', 'PowerPlayDescription_Bet'],
  [POWER.Duel]: ['port.power.Duel', 'port.power.DuelText'],
  [POWER.Buddyup]: ['port.power.Buddyup', 'port.power.BuddyupText'],
  [POWER.Freeze]: ['PowerPlayName_Freeze', 'PowerPlayDescription_Freeze'],
  [POWER.Bomb]: ['PowerPlayName_Bomb', 'PowerPlayDescription_Bomb'],
  [POWER.Overload]: ['PowerPlayName_Conceal', 'PowerPlayDescription_Conceal'],
  [POWER.Paint]: ['PowerPlayName_Paint', 'PowerPlayDescription_Paint'],
  [POWER.Flashpoints]: ['PowerPlayName_Flashpoints', 'PowerPlayDescription_Flashpoints'],
  [POWER.Mask]: ['PowerPlayName_Conceal', 'PowerPlayDescription_Conceal'],
  [POWER.GloopFreeze]: ['PowerPlayName_PaintFreeze', 'PowerPlayDescription_PaintFreeze'],
  [POWER.FreezeBomb]: ['PowerPlayName_FreezeBomb', 'PowerPlayDescription_FreezeBomb'],
  [POWER.GloopNibblers]: ['PowerPlayName_PaintConceal', 'PowerPlayDescription_PaintConceal'],
};

export function powerKeys(type) {
  return POWER_KEYS[type] || ['port.power.Unknown', ''];
}

// Short CSS class per power type, for the neutral badges.
export function powerClass(type) {
  switch (type) {
    case POWER.Freeze: return 'pp-ice';
    case POWER.Bomb: return 'pp-bomb';
    case POWER.Paint: return 'pp-gloop';
    case POWER.Mask: case POWER.Overload: return 'pp-nibble';
    case POWER.GloopFreeze: case POWER.FreezeBomb: case POWER.GloopNibblers: return 'pp-double';
    case POWER.Bet: return 'pp-bet';
    case POWER.Flashpoints: return 'pp-points';
    default: return 'pp-other';
  }
}

// Seconds left of a phase that started at startedAt (ms) and lasts duration (s).
export function secondsLeft(startedAt, duration, now) {
  if (!(duration > 0)) return 0;
  return Math.max(0, duration - Math.max(0, now - startedAt) / 1000);
}

// ---------------------------------------------------------------- trivia obstacles

export const ICE_LAYERS = 3;
export const GLOOP_LAYERS = 2;
export const BOMBS_PER_ATTACK = 3;
export const WIPE_PX_PER_LAYER = 260;
export const NIBBLE_SHARE = 0.4;

// Seeded random (mulberry32) so a layout is stable for a question.
export function seededRandom(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

export function hashString(s) {
  let h = 2166136261;
  for (const ch of String(s || '')) {
    h ^= ch.codePointAt(0);
    h = Math.imul(h, 16777619) >>> 0;
  }
  return h;
}

// Replace about `share` of the letters with '_' (spaces and the first letter stay).
export function nibble(text, random, share = NIBBLE_SHARE) {
  const chars = Array.from(String(text || ''));
  const letters = [];
  chars.forEach((c, i) => { if (i > 0 && /\p{L}|\p{N}/u.test(c)) letters.push(i); });
  const n = Math.round(letters.length * share);
  for (let k = 0; k < n && letters.length; k++) {
    const j = Math.floor(random() * letters.length);
    chars[letters[j]] = '_';
    letters.splice(j, 1);
  }
  return chars.join('');
}

// effects: the view's [{ type, count, parts }]; answers: count of answers.
export function buildObstacles(effects, answers, random) {
  const parts = new Set();
  let bombAttacks = 0;
  for (const e of effects || []) {
    for (const p of e.parts || []) parts.add(p);
    if ((e.parts || []).includes('bombs')) bombAttacks += Math.max(1, e.count || 1);
  }
  const bombs = [];
  for (let i = 0; i < bombAttacks * BOMBS_PER_ATTACK; i++) {
    bombs.push({
      id: i,
      answer: Math.floor(random() * answers),
      x: 0.1 + random() * 0.8,
      y: 0.2 + random() * 0.6,
    });
  }
  return {
    ice: parts.has('ice') ? ICE_LAYERS : 0,
    gloop: parts.has('gloop') ? GLOOP_LAYERS : 0,
    nibblers: parts.has('nibblers'),
    bombs,
  };
}

// Mutable per-answer obstacle state and the stats of ClientTriviaAnswer.
export function createObstacleState(layout, answers = 4) {
  const ice = Array.from({ length: answers }, () => layout.ice);
  const gloop = Array.from({ length: answers }, () => layout.gloop);
  const rubbed = Array.from({ length: answers }, () => 0);
  const live = new Set(layout.bombs.map((b) => b.id));
  let exploded = 0;
  let wrong = 0;

  return {
    ice: (i) => ice[i] || 0,
    gloop: (i) => gloop[i] || 0,
    blocked: (i) => (ice[i] || 0) > 0 || (gloop[i] || 0) > 0,
    bombLive: (id) => live.has(id),
    // one tap on the ice of answer i; returns the layers left
    tapIce(i) {
      if (gloop[i] > 0 || !(ice[i] > 0)) return ice[i] || 0;
      ice[i] -= 1;
      return ice[i];
    },
    // rubbing distance in CSS px on answer i; returns the gloop layers left
    wipe(i, px) {
      if (!(gloop[i] > 0) || !(px > 0)) return gloop[i] || 0;
      rubbed[i] += px;
      while (gloop[i] > 0 && rubbed[i] >= WIPE_PX_PER_LAYER) {
        rubbed[i] -= WIPE_PX_PER_LAYER;
        gloop[i] -= 1;
      }
      if (gloop[i] === 0) rubbed[i] = 0;
      return gloop[i];
    },
    explode(id) {
      if (!live.delete(id)) return false;
      exploded += 1;
      return true;
    },
    wrongTap() { wrong += 1; },
    stats() {
      const take = (arr, total) => arr.map((left) => (total ? total - left : 0)).concat([0, 0, 0, 0]).slice(0, 4);
      return {
        bombs: exploded,
        wrong,
        paintTotal: layout.gloop,
        paint: take(gloop, layout.gloop),
        iceTotal: layout.ice,
        ice: take(ice, layout.ice),
      };
    },
  };
}

// ---------------------------------------------------------------- linking

export const LINK_WINDOW = 5;

// Which items are on screen: up to `size` unlinked items of side a, and as
// many of side b, preferring the partners of the shown a items (so a fair
// match is always possible), then items whose partner is already used.
export function linkWindow(items, links, size = LINK_WINDOW) {
  const used = new Set();
  for (const l of links) { used.add(l.from); used.add(l.to); }
  const a = items.filter((i) => i.side === 'a' && !used.has(i.index));
  const b = items.filter((i) => i.side === 'b' && !used.has(i.index));
  const left = a.slice(0, size);
  const want = new Set();
  for (const x of left) if (Number.isInteger(x.match)) want.add(x.match);
  const partners = b.filter((y) => want.has(y.index) || left.some((x) => y.match === x.index));
  const rest = b.filter((y) => !partners.includes(y));
  const orphans = rest.filter((y) => !Number.isInteger(y.match) || used.has(y.match));
  const others = rest.filter((y) => !orphans.includes(y));
  const right = [...partners, ...orphans, ...others].slice(0, left.length);
  return { left, right, remaining: Math.min(a.length, b.length) };
}

// Stable shuffle by a seed (Fisher-Yates over a copy).
export function shuffled(list, random) {
  const out = list.slice();
  for (let i = out.length - 1; i > 0; i--) {
    const j = Math.floor(random() * (i + 1));
    [out[i], out[j]] = [out[j], out[i]];
  }
  return out;
}

// Art mode: the app's round colours, derived from the game's background tint.
// Defaults are the lobby blue of the app (PlainBackground, first and second tint).
const ART_DEFAULT = { plain: [47, 180, 240], a: [45, 182, 243], b: [65, 202, 255], dark: [41, 70, 119] };

export function artTheme(theme) {
  const bg = theme && Array.isArray(theme.background) ? theme.background : null;
  // black tints (challenge rounds, finale) keep the default look
  if (!bg || bg[0] + bg[1] + bg[2] < 30) return { ...ART_DEFAULT };
  const scale = (c, f) => c.map((v) => Math.max(0, Math.min(255, Math.round(v * f))));
  return { plain: scale(bg, 0.78), a: bg.slice(0, 3), b: mix(bg, [255, 255, 255], 0.14), dark: scale(bg, 0.45) };
}

export function artThemeVars(theme) {
  const t = artTheme(theme);
  return { '--kip-plain': rgb(t.plain), '--kip-a': rgb(t.a), '--kip-b': rgb(t.b), '--kip-dark': rgb(t.dark) };
}

// Atlas sprite of a power play (argb atlas).
const POWER_SPRITES = {
  [POWER.Bet]: 'PowerPlayIcon_Bet', [POWER.Freeze]: 'PowerPlayIcon_Freeze', [POWER.Bomb]: 'PowerPlayIcon_Bomb',
  [POWER.Paint]: 'PowerPlayIcon_Paint', [POWER.Mask]: 'PowerPlayIcon_Conceal', [POWER.Overload]: 'PowerPlayIcon_Conceal', [POWER.Flashpoints]: 'PowerPlayIcon_Flashpoints',
  [POWER.GloopFreeze]: 'PowerPlayIcon_PaintFreeze', [POWER.FreezeBomb]: 'PowerPlayIcon_FreezeBomb',
  [POWER.GloopNibblers]: 'PowerPlayIcon_PaintConceal',
};

export function powerSprite(type) {
  return POWER_SPRITES[type] || null;
}
