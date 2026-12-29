// One character's mask, ready to draw: the face finder, the renderer and the
// last plain picture, so the mask can still be moved after the photo is taken.

import { createFaceFinder } from './face-finder.js';
import { createMaskRenderer } from './mask-renderer.js';
import { defaultPoints } from './mask-fit.js';
import { decodeMask } from './mask-data.js';

const FULL = (c) => ({ sx: 0, sy: 0, sw: c.width, sh: c.height, mirror: false });
let sharedFinder = null; // loading it takes a moment: one for the whole page

export function warmFaceFinder(make = createFaceFinder) {
  if (!sharedFinder) {
    sharedFinder = make();
    sharedFinder.catch(() => { sharedFinder = null; });
  }
  return sharedFinder;
}

// parts: see mask-data.js
export async function createMask(parts, { document = globalThis.document, size = 512, finder: given = null, renderer: drawer = null } = {}) {
  const [finder, data] = await Promise.all([given || warmFaceFinder(), decodeMask(parts)]);
  const renderer = drawer || createMaskRenderer({ canvas: document.createElement('canvas'), size });
  renderer.setMask(data);
  const plain = document.createElement('canvas');
  plain.width = size;
  plain.height = size;
  const plainCtx = plain.getContext('2d');
  let points = null;

  return {
    plain,
    get found() { return !!points; },
    // Live video: puts the mask over the square frame just drawn into ctx (portrait.js decorate hook).
    decorate(ctx) {
      plainCtx.drawImage(ctx.canvas, 0, 0);
      points = finder.find(plain);
      renderer.draw(plain, FULL(plain), points);
      ctx.drawImage(renderer.canvas, 0, 0);
    },
    // A finished photo. Without a face in it the mask starts in the middle, to be moved by hand.
    setPhoto(image) {
      plainCtx.drawImage(image, 0, 0, size, size);
      points = null;
      for (let i = 0; i < 3 && !points; i++) points = finder.find(plain);
      return !!points;
    },
    // Draws the photo into ctx, with the mask moved by adjust ({ x, y, scale, turn }) or without it (null).
    drawPhoto(ctx, adjust) {
      if (!adjust) { ctx.drawImage(plain, 0, 0); return; }
      renderer.draw(plain, FULL(plain), points || defaultPoints(data.doc.points), adjust);
      ctx.drawImage(renderer.canvas, 0, 0);
    },
    destroy() { renderer.destroy(); },
  };
}
