// JPEG encoding with the portrait size rule, and the placeholder portrait for
// phones without a camera. Import-safe in Node.

// Portrait rule: the game shows a 512x512 JPEG in the round player frame;
// the original app kept its uploads under its 64 KB batch buffer.
export const JPEG_RULE = Object.freeze({
  size: 512,
  qualities: Object.freeze([0.8, 0.65, 0.5, 0.35, 0.2]),
  cap: 64000,
});

// encodeAt(quality) -> Promise<Uint8Array>. The first quality whose JPEG is
// under the cap wins.
export async function encodeJpegRule(encodeAt) {
  let jpeg = null;
  let quality = 0;
  for (quality of JPEG_RULE.qualities) {
    jpeg = await encodeAt(quality);
    if (!jpeg || !jpeg.length) throw new Error('jpeg encode returned empty data');
    if (jpeg.length < JPEG_RULE.cap) return { jpeg, quality };
  }
  throw new Error(`jpeg too big: ${jpeg.length} bytes at quality ${quality}`);
}

async function blobBytes(blob) {
  return new Uint8Array(await blob.arrayBuffer());
}

// Encoder for a canvas (HTMLCanvasElement or OffscreenCanvas).
export function canvasJpegEncoder(canvas) {
  return async (quality) => {
    let blob;
    if (typeof canvas.convertToBlob === 'function') {
      blob = await canvas.convertToBlob({ type: 'image/jpeg', quality });
    } else {
      blob = await new Promise((resolve) => canvas.toBlob(resolve, 'image/jpeg', quality));
    }
    if (!blob) throw new Error('canvas could not encode a jpeg');
    return blobBytes(blob);
  };
}

export function encodeCanvasJpeg(canvas) {
  return encodeJpegRule(canvasJpegEncoder(canvas));
}

// Background colours for placeholder portraits (from the drawing palette,
// light and dark enough for a white initial).
const PLACEHOLDER_COLOURS = [
  [243, 60, 43], [32, 63, 230], [114, 75, 43], [183, 100, 167],
  [0, 164, 81], [103, 45, 135], [245, 146, 27], [162, 119, 75],
];

export function placeholderStyle(name) {
  const s = typeof name === 'string' ? name.trim() : '';
  const first = s ? String.fromCodePoint(s.codePointAt(0)) : '';
  const initial = first ? first.toLocaleUpperCase() : '?';
  let hash = 2166136261;
  for (const ch of s) {
    hash ^= ch.codePointAt(0);
    hash = Math.imul(hash, 16777619) >>> 0;
  }
  const [r, g, b] = PLACEHOLDER_COLOURS[hash % PLACEHOLDER_COLOURS.length];
  return { initial, background: `rgb(${r}, ${g}, ${b})` };
}

export function drawPlaceholder(ctx, name, width = 512, height = 512) {
  const { initial, background } = placeholderStyle(name);
  ctx.fillStyle = background;
  ctx.fillRect(0, 0, width, height);
  ctx.fillStyle = 'rgba(255, 255, 255, 0.12)';
  ctx.beginPath();
  ctx.arc(width / 2, height * 0.45, width * 0.36, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = '#ffffff';
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.font = `bold ${Math.round(width * 0.5)}px sans-serif`;
  ctx.fillText(initial, width / 2, height * 0.47);
}
