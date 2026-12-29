// createMedia: the camera, the selfie renderer and capture used by the
// screens. Browser pieces are created lazily, so importing this module in
// Node is safe.

import { createCamera } from './camera.js';
import { createPortraitRenderer } from './portrait.js';
import { encodeCanvasJpeg, drawPlaceholder, JPEG_RULE } from './capture.js';
import { feedRect } from './feeduv.js';
import { maskParts } from './mask-data.js';
import { takeLivePhoto } from './live-window.js';

export function createMedia({
  log = null,
  document = globalThis.document,
  assets = null,
  liveUrl = '', // https address of live.html, for phones that get no camera on this page
  mediaDevices = globalThis.navigator?.mediaDevices,
  clock = globalThis,
} = {}) {
  const camera = createCamera({ mediaDevices, document, clock, log });

  const parts = new Map(); // avatar -> promise of its mask files

  return {
    camera,
    liveUrl,
    // The character's mask files, or null when the page was built without them.
    maskParts(avatarId) {
      const path = assets && assets.mask ? assets.mask(avatarId) : null;
      if (!path) return null;
      if (!parts.has(avatarId)) {
        const p = maskParts(path);
        p.catch(() => parts.delete(avatarId));
        parts.set(avatarId, p);
      }
      return parts.get(avatarId);
    },
    // Mask ready to draw (mask.js), or null. The code behind it is loaded only now.
    async createMask(avatarId) {
      const files = this.maskParts(avatarId);
      if (!files) return null;
      const { createMask } = await import('./mask.js');
      return createMask(await files, { document });
    },
    warmMasks() {
      if (assets && assets.hasMasks) import('./mask.js').then((m) => m.warmFaceFinder()).catch((e) => log?.warn?.(`face finder: ${e && e.message}`));
    },
    takeLivePhoto(setup) { return takeLivePhoto(liveUrl, setup); },
    // opts: { avatarId, decorate } (see portrait.js for the decorate hook)
    createRenderer(opts = {}) {
      const r = createPortraitRenderer({ document, log, ...opts });
      r.attach(camera);
      return r;
    },
    encodeJpeg(canvas) {
      return encodeCanvasJpeg(canvas);
    },
    // A photo from the phone's own camera app (the page has no live camera without https): square centre, upright.
    async photoCanvas(file) {
      const url = URL.createObjectURL(file);
      try {
        const img = document.createElement('img');
        img.src = url;
        await img.decode();
        const r = feedRect(img.naturalWidth, img.naturalHeight, { feed: 'square' });
        if (!r.sw) throw new Error('empty photo');
        const c = document.createElement('canvas');
        c.width = JPEG_RULE.size;
        c.height = JPEG_RULE.size;
        c.getContext('2d').drawImage(img, r.sx, r.sy, r.sw, r.sh, 0, 0, c.width, c.height);
        return c;
      } finally {
        URL.revokeObjectURL(url);
      }
    },
    async photoPortrait(file) {
      return (await encodeCanvasJpeg(await this.photoCanvas(file))).jpeg;
    },
    async placeholderPortrait(name) {
      const c = document.createElement('canvas');
      c.width = JPEG_RULE.size;
      c.height = JPEG_RULE.size;
      drawPlaceholder(c.getContext('2d'), name, JPEG_RULE.size, JPEG_RULE.size);
      const { jpeg } = await encodeCanvasJpeg(c);
      return jpeg;
    },
  };
}
