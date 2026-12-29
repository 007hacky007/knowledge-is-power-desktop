// Build-time art (from the person's own APK) described by art/manifest.json.
// Without it every lookup returns null and the page uses its neutral style.

const SAFE_PATH = /^[A-Za-z0-9._~ ()+,-]+(\/[A-Za-z0-9._~ ()+,-]+)*$/;

export function isSafePath(p) {
  if (typeof p !== 'string' || !p || !SAFE_PATH.test(p)) return false;
  return !p.split('/').some((seg) => seg === '..' || seg === '.');
}

function num(v) {
  return typeof v === 'number' && Number.isFinite(v) ? v : NaN;
}

// Border of a 9-sliced sprite. Arrays are [left, right, top, bottom], the
// order of the prefab fields (borderLeft, borderRight, borderTop, borderBottom).
export function normalizeBorder(b) {
  const out = { left: 0, right: 0, top: 0, bottom: 0 };
  const take = (v) => (Number.isFinite(v) && v > 0 ? v : 0);
  if (Array.isArray(b)) {
    out.left = take(b[0]); out.right = take(b[1]); out.top = take(b[2]); out.bottom = take(b[3]);
  } else if (b && typeof b === 'object') {
    out.left = take(b.left); out.right = take(b.right); out.top = take(b.top); out.bottom = take(b.bottom);
  }
  return out;
}

function pathMap(obj) {
  const out = {};
  if (!obj || typeof obj !== 'object' || Array.isArray(obj)) return out;
  for (const [k, v] of Object.entries(obj)) if (isSafePath(v)) out[k] = v;
  return out;
}

function parseAtlas(a) {
  if (!a || typeof a !== 'object' || !isSafePath(a.image) || !(num(a.width) > 0) || !(num(a.height) > 0)) return null;
  const sprites = {};
  for (const [name, sp] of Object.entries(a.sprites || {})) {
    if (!sp || typeof sp !== 'object') continue;
    const x = num(sp.x), y = num(sp.y), w = num(sp.w), hh = num(sp.h);
    if (!(x >= 0 && y >= 0 && w > 0 && hh > 0 && x + w <= a.width && y + hh <= a.height)) continue;
    sprites[name] = { x, y, w, h: hh, border: normalizeBorder(sp.border) };
  }
  return { image: a.image, width: a.width, height: a.height, mode: a.mode === 'mask' ? 'mask' : 'colour', sprites };
}

export function parseManifest(json) {
  if (!json || typeof json !== 'object' || Array.isArray(json) || json.schema !== 1) return null;
  let atlas = null;
  const a = json.atlas;
  if (a && typeof a === 'object' && isSafePath(a.image) && num(a.width) > 0 && num(a.height) > 0) {
    const sprites = {};
    for (const [name, s] of Object.entries(a.sprites || {})) {
      if (!s || typeof s !== 'object') continue;
      const x = num(s.x), y = num(s.y), w = num(s.w), hh = num(s.h);
      if (!(x >= 0 && y >= 0 && w > 0 && hh > 0 && x + w <= a.width && y + hh <= a.height)) continue;
      sprites[name] = { x, y, w, h: hh, border: normalizeBorder(s.border) };
    }
    atlas = { image: a.image, width: a.width, height: a.height, sprites };
  }
  const atlases = {};
  if (json.atlases && typeof json.atlases === 'object' && !Array.isArray(json.atlases)) {
    for (const [key, a2] of Object.entries(json.atlases)) {
      const parsed = parseAtlas(a2);
      if (parsed) atlases[key] = parsed;
    }
  }
  const avatars = {};
  if (json.avatars && typeof json.avatars === 'object') {
    for (const [id, kinds] of Object.entries(json.avatars)) {
      const m = pathMap(kinds);
      if (Object.keys(m).length) avatars[id] = m;
    }
  }
  const doors = Array.isArray(json.doors)
    ? json.doors.map((d) => pathMap(d))
    : [];
  const ui = {};
  if (json.ui && typeof json.ui === 'object') {
    for (const [k, v] of Object.entries(json.ui)) {
      if (isSafePath(v)) ui[k] = v;
      else if (Array.isArray(v)) ui[k] = v.filter(isSafePath);
    }
  }
  const scenarios = {};
  if (json.scenarios && typeof json.scenarios === 'object') {
    for (const [id, s] of Object.entries(json.scenarios)) {
      if (!s || typeof s !== 'object') continue;
      const background = isSafePath(s.background) ? s.background : null;
      const card = isSafePath(s.card) ? s.card : null;
      if (!background && !card) continue;
      scenarios[String(id)] = { background, card, tiled: s.tiled === true };
    }
  }
  return {
    schema: 1,
    atlas,
    atlases,
    avatars,
    doors,
    masks: pathMap(json.masks),
    liveCamera: typeof json.liveCamera === 'string' && /^(https:\/\/|http:\/\/localhost[:/])/.test(json.liveCamera) ? json.liveCamera : '',
    ui,
    effects: pathMap(json.effects),
    cards: pathMap(json.cards),
    scenarios,
    logos: pathMap(json.logos),
    fonts: pathMap(json.fonts),
    sounds: pathMap(json.sounds),
  };
}

// `u` is a page-relative path (gets percent-encoded) or an absolute URL
// (already encoded, e.g. from new URL().href or a blob: URL).
export function cssUrl(u) {
  const s = String(u);
  const enc = /^[A-Za-z][A-Za-z0-9+.-]*:/.test(s) ? s : encodeURI(s);
  return `url("${enc.replace(/["\\]/g, (c) => `\\${c}`)}")`;
}

// Absolute form of a page-relative URL. A relative url() inside a CSS custom
// property resolves against the stylesheet that uses var(), not the page, so
// variables must carry absolute URLs. Without a document it stays relative.
export function absoluteUrl(u, doc = globalThis.document) {
  const s = String(u);
  const base = doc && typeof doc.baseURI === 'string' ? doc.baseURI : '';
  if (!base || s.startsWith('blob:') || s.startsWith('data:')) return s;
  try {
    return new URL(s, base).href;
  } catch {
    return s;
  }
}

function pct(v) {
  const r = Math.round(v * 10000) / 10000;
  return `${r}%`;
}

// CSS background showing one atlas sprite stretched over the whole element,
// independent of the element size.
export function spriteBackground(s) {
  const sizeX = (s.sheetW / s.w) * 100;
  const sizeY = (s.sheetH / s.h) * 100;
  const posX = s.sheetW === s.w ? 0 : (s.x / (s.sheetW - s.w)) * 100;
  const posY = s.sheetH === s.h ? 0 : (s.y / (s.sheetH - s.h)) * 100;
  return {
    backgroundImage: cssUrl(s.url),
    backgroundRepeat: 'no-repeat',
    backgroundSize: `${pct(sizeX)} ${pct(sizeY)}`,
    backgroundPosition: `${pct(posX)} ${pct(posY)}`,
  };
}

// border-image settings for a 9-sliced sprite (the image itself must be the
// cropped sprite, see spriteImageUrl). `scale` = CSS px per sprite pixel.
export function nineSlice(s, scale = 1) {
  if (!s || !s.border) return null;
  const b = s.border;
  if (!(b.top || b.right || b.bottom || b.left)) return null;
  const px = (v) => `${Math.round(v * scale * 1000) / 1000}px`;
  // a sprite that is all corners (borders add up to its size, like the app's answer_border) keeps
  // a 2 px middle, which the engine stretches along the edges
  const cap = (v, other, size) => (v + other > size - 2 ? Math.min(v, Math.max(0, Math.floor((size - 2) / 2))) : v);
  const sl = s.w > 2 && s.h > 2
    ? { top: cap(b.top, b.bottom, s.h), bottom: cap(b.bottom, b.top, s.h), left: cap(b.left, b.right, s.w), right: cap(b.right, b.left, s.w) } : b;
  return {
    borderStyle: 'solid',
    borderImageSlice: `${sl.top} ${sl.right} ${sl.bottom} ${sl.left} fill`,
    borderWidth: `${px(b.top)} ${px(b.right)} ${px(b.bottom)} ${px(b.left)}`,
  };
}

const LOGO_CODES = { es: 'ES', fr: 'FR', it: 'IT', pl: 'PL', pt: 'PT', ru: 'RU' };

export function logoCode(lang) {
  const prim = String(lang || '').toLowerCase().split('-')[0];
  return LOGO_CODES[prim] || 'EN';
}

const FONT_FAMILIES = {
  heading: 'IwykHeading', body: 'IwykBody', text: 'IwykText', slab: 'IwykSlab',
  cyrillic: 'IwykCyrillic', typewriter: 'IwykTypewriter', symbols: 'IwykSymbols', arabic: 'KipArabic',
};

const FALLBACK_STACK = 'system-ui, -apple-system, "Segoe UI", Roboto, sans-serif';

function createAssets(manifest, base) {
  const m = manifest;
  const full = (p) => (p ? `${base}${p}` : null);
  const spriteImageCache = new Map();

  const assets = {
    mode: m ? 'art' : 'neutral',
    manifest: m,
    url(key) {
      if (!m || typeof key !== 'string') return null;
      let cur = m;
      for (const part of key.split('.')) {
        if (cur === null || typeof cur !== 'object') return null;
        cur = cur[part];
      }
      return typeof cur === 'string' && isSafePath(cur) ? full(cur) : null;
    },
    sprite(name, atlasKey) {
      if (!m) return null;
      const has = (o) => Object.prototype.hasOwnProperty.call(o, name);
      const shared = m.atlas ? [{ ...m.atlas, mode: 'mask' }] : [];
      const others = Object.entries(m.atlases || {}).filter(([k]) => !atlasKey || k === atlasKey).map(([, v]) => v);
      const pool = atlasKey === 'shared' ? shared : atlasKey ? others : [...shared, ...others];
      for (const a2 of pool) {
        if (has(a2.sprites)) {
          const sp = a2.sprites[name];
          return { url: full(a2.image), x: sp.x, y: sp.y, w: sp.w, h: sp.h, sheetW: a2.width, sheetH: a2.height, border: { ...sp.border }, mode: a2.mode };
        }
      }
      return null;
    },
    avatar(id, kind = 'plain') {
      const a2 = m && m.avatars[id];
      return a2 && a2[kind] ? full(a2[kind]) : null;
    },
    hasMasks: !!(m && Object.keys(m.masks).length),
    mask(id) {
      return m && m.masks[id] ? full(m.masks[id]) : null;
    },
    door(index, kind = 'door') {
      const d = m && m.doors.length ? m.doors[((index % m.doors.length) + m.doors.length) % m.doors.length] : null;
      return d && d[kind] ? full(d[kind]) : null;
    },
    // A sprite multiplied by (colour atlases) or filled with (alpha-only atlases) a CSS colour,
    // as a blob URL of the cropped sprite. Cached per name and colour.
    tintedUrl(name, color, atlasKey, gain = 1) {
      const s = assets.sprite(name, atlasKey);
      if (!s) return Promise.resolve(null);
      const key = `${atlasKey || ''}|${name}|${color}|${gain}`;
      if (!spriteImageCache.has(key)) spriteImageCache.set(key, tintSprite(s, color, gain).catch(() => null));
      return spriteImageCache.get(key);
    },
    // Paint a sprite into el: stretched, or 9-sliced when `slice` (CSS px per sprite px) is given.
    async paint(el, name, { tint = null, slice = 0, atlas, gain = 1 } = {}) {
      const s = assets.sprite(name, atlas);
      if (!s || !el) return false;
      const u = tint ? await assets.tintedUrl(name, tint, atlas, gain) : await cropUrl(s, spriteImageCache, `${atlas || ''}|${name}|`);
      if (!u) return false;
      if (slice > 0 && nineSlice(s, slice)) {
        Object.assign(el.style, nineSlice(s, slice));
        el.style.borderImageSource = cssUrl(u);
        el.classList.add('nine');
      } else {
        el.style.backgroundImage = cssUrl(u);
        el.style.backgroundSize = '100% 100%';
        el.style.backgroundRepeat = 'no-repeat';
        el.classList.add('sprite');
      }
      return true;
    },
    applySprite(el, name) {
      const s = assets.sprite(name);
      if (!s || !el || !el.style) return false;
      Object.assign(el.style, spriteBackground(s));
      if (el.classList) el.classList.add('sprite');
      return true;
    },
    // A cropped copy of one sprite as a blob URL (for border-image 9-slices).
    spriteImageUrl(name) {
      const s = assets.sprite(name);
      if (!s) return Promise.resolve(null);
      if (!spriteImageCache.has(name)) spriteImageCache.set(name, cropSprite(s).catch(() => null));
      return spriteImageCache.get(name);
    },
    async applyNineSlice(el, name, scale = 0.5) {
      const s = assets.sprite(name);
      const css = nineSlice(s, scale);
      if (!css || !el) return false;
      const u = await assets.spriteImageUrl(name);
      if (!u) return false;
      Object.assign(el.style, css);
      el.style.borderImageSource = cssUrl(u);
      if (el.classList) el.classList.add('nine');
      return true;
    },
    card(cardId) {
      return m && Object.prototype.hasOwnProperty.call(m.cards, cardId) ? full(m.cards[cardId]) : null;
    },
    scenario(id) {
      const s = m && m.scenarios[String(id)];
      return s ? { background: full(s.background), card: full(s.card), tiled: s.tiled } : null;
    },
    effectMap(name) {
      return m && Object.prototype.hasOwnProperty.call(m.effects, name) ? full(m.effects[name]) : null;
    },
    logo(langCode) {
      if (!m) return null;
      return full(m.logos[logoCode(langCode)] || m.logos.EN || null);
    },
    sound(event) {
      return m && Object.prototype.hasOwnProperty.call(m.sounds, event) ? full(m.sounds[event]) : null;
    },
    fonts: {
      heading: m ? full(m.fonts.heading) : null,
      body: m ? full(m.fonts.body) : null,
      text: m ? full(m.fonts.text) : null,
      // Load the font files and expose them as CSS variables on `root`.
      async load(root) {
        if (!m) return false;
        const FF = globalThis.FontFace;
        const doc = globalThis.document;
        if (!FF || !doc || !doc.fonts) return false;
        const loaded = new Set();
        await Promise.all(Object.entries(FONT_FAMILIES).map(async ([key, family]) => {
          const u = m.fonts[key];
          if (!u) return;
          try {
            const face = new FF(family, cssUrl(full(u)), { display: 'swap' });
            doc.fonts.add(face);
            await face.load();
            loaded.add(key);
          } catch {
            // a broken font file just keeps the fallback stack
          }
        }));
        const fam = (key) => (loaded.has(key) ? `"${FONT_FAMILIES[key]}", ` : '');
        const cyr = fam('cyrillic') + fam('arabic');
        const target = root || doc.documentElement;
        target.style.setProperty('--font-heading', `${fam('heading')}${cyr}${FALLBACK_STACK}`);
        target.style.setProperty('--font-body', `${fam('body')}${cyr}${FALLBACK_STACK}`);
        target.style.setProperty('--font-text', `${fam('text')}${cyr}${FALLBACK_STACK}`);
        return loaded.size > 0;
      },
    },
    // Body class and CSS variables for the art theme.
    applyTheme(body) {
      const b = body || globalThis.document?.body;
      if (!b) return;
      b.classList.toggle('art', !!m);
      b.classList.toggle('neutral', !m);
      if (!m) return;
      const doc = b.ownerDocument || globalThis.document;
      const set = (name, u) => { if (u) b.style.setProperty(name, cssUrl(absoluteUrl(u, doc))); };
      set('--art-table', assets.url('ui.tableTop'));
      set('--art-polaroid', assets.url('ui.polaroid'));
      set('--art-polaroid-light', assets.url('ui.polaroidLight'));
      set('--art-photo-frame', assets.url('ui.photoFrame'));
      set('--art-text-card', assets.url('ui.textCard'));
      set('--art-joker', assets.url('ui.joker'));
      set('--art-feed', assets.url('ui.blankFeed'));
      set('--art-sunburst', assets.url('ui.sunburst'));
    },
  };
  return assets;
}

async function drawSprite(s) {
  const res = await fetch(s.url);
  if (!res.ok) return null;
  const bmp = await createImageBitmap(await res.blob(), s.x, s.y, s.w, s.h);
  const canvas = globalThis.OffscreenCanvas ? new OffscreenCanvas(s.w, s.h) : Object.assign(document.createElement('canvas'), { width: s.w, height: s.h });
  canvas.getContext('2d').drawImage(bmp, 0, 0);
  return canvas;
}

async function canvasCopy(canvas) {
  const c = globalThis.OffscreenCanvas ? new OffscreenCanvas(canvas.width, canvas.height) : Object.assign(document.createElement('canvas'), { width: canvas.width, height: canvas.height });
  c.getContext('2d').drawImage(canvas, 0, 0);
  return c;
}

async function canvasUrl(canvas) {
  const blob = canvas.convertToBlob ? await canvas.convertToBlob({ type: 'image/png' })
    : await new Promise((r) => canvas.toBlob(r, 'image/png'));
  return blob ? URL.createObjectURL(blob) : null;
}

async function cropUrl(s, cache, key) {
  if (!cache.has(key)) cache.set(key, cropSprite(s).catch(() => null));
  return cache.get(key);
}

// gain > 1 brightens a dark colour sprite after tinting (the app's shader lifts them)
async function tintSprite(s, color, gain = 1) {
  const base = await drawSprite(s);
  if (!base) return null;
  const ctx = base.getContext('2d');
  if (s.mode === 'mask') {
    ctx.globalCompositeOperation = 'source-in';
    ctx.fillStyle = color;
    ctx.fillRect(0, 0, s.w, s.h);
  } else {
    const alpha = await drawSprite(s);
    ctx.globalCompositeOperation = 'multiply';
    ctx.fillStyle = color;
    ctx.fillRect(0, 0, s.w, s.h);
    ctx.globalCompositeOperation = 'destination-in';
    ctx.drawImage(alpha, 0, 0);
    if (gain > 1) {
      const lit = await canvasCopy(base);
      ctx.globalCompositeOperation = 'lighter';
      for (let g = gain - 1; g > 0; g -= 1) {
        ctx.globalAlpha = Math.min(1, g);
        ctx.drawImage(lit, 0, 0);
      }
      ctx.globalAlpha = 1;
    }
  }
  return canvasUrl(base);
}

async function cropSprite(s) {
  const res = await fetch(s.url);
  if (!res.ok) return null;
  const bmp = await createImageBitmap(await res.blob(), s.x, s.y, s.w, s.h);
  const canvas = globalThis.OffscreenCanvas ? new OffscreenCanvas(s.w, s.h) : Object.assign(document.createElement('canvas'), { width: s.w, height: s.h });
  canvas.getContext('2d').drawImage(bmp, 0, 0);
  const blob = canvas.convertToBlob ? await canvas.convertToBlob({ type: 'image/png' })
    : await new Promise((r) => canvas.toBlob(r, 'image/png'));
  return blob ? URL.createObjectURL(blob) : null;
}

export async function loadAssets({ fetch: fetchFn, base = '' } = {}) {
  const f = fetchFn || globalThis.fetch?.bind(globalThis);
  let manifest = null;
  if (f) {
    try {
      const res = await f(`${base}art/manifest.json`, { cache: 'no-cache' });
      if (res && res.ok) manifest = parseManifest(await res.json());
    } catch {
      manifest = null;
    }
  }
  return createAssets(manifest, base);
}

// Neutral assets without any fetch (used when loading itself fails).
export function neutralAssets() {
  return createAssets(null, '');
}
