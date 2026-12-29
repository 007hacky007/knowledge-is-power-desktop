// Live selfie renderer: a square 2D canvas showing the centre of the camera
// frame (mirrored for the front camera), captured as a 512x512 JPEG.
//
// `decorate(ctx2d, size, info)` is called after every camera frame is drawn, on
// screen and in the capture; the character's mask (mask.js) is put on there.
// `info` is { avatarId, mirrored, capture }.

import { feedRect } from './feeduv.js';
import { encodeCanvasJpeg, JPEG_RULE } from './capture.js';

function hasFrame(video) {
  return !!video && video.readyState >= 2 && video.videoWidth > 0 && video.videoHeight > 0;
}

export function createPortraitRenderer({
  size = JPEG_RULE.size,
  document = globalThis.document,
  log = null,
  raf = globalThis.requestAnimationFrame?.bind(globalThis),
  caf = globalThis.cancelAnimationFrame?.bind(globalThis),
  decorate = null,
  avatarId = '',
  encode = encodeCanvasJpeg,
} = {}) {
  const canvas = document.createElement('canvas');
  canvas.width = size;
  canvas.height = size;
  const ctx = canvas.getContext('2d');
  let camera = null;
  let running = false;
  let frameReq = null;
  let destroyed = false;
  let decorator = typeof decorate === 'function' ? decorate : null;

  function mirrored() {
    return !!camera && camera.facing !== 'environment';
  }

  function blank() {
    ctx.fillStyle = '#1f1f1f';
    ctx.fillRect(0, 0, size, size);
  }

  function render(capture = false) {
    if (destroyed || !ctx) return false;
    const video = camera && camera.active ? camera.video : null;
    if (!hasFrame(video)) {
      blank();
      return false;
    }
    try {
      const r = feedRect(video.videoWidth, video.videoHeight, { feed: 'square', mirror: mirrored() });
      ctx.save();
      if (r.mirror) {
        ctx.translate(size, 0);
        ctx.scale(-1, 1);
      }
      ctx.drawImage(video, r.sx, r.sy, r.sw, r.sh, 0, 0, size, size);
      ctx.restore();
      if (decorator) decorator(ctx, size, { avatarId, mirrored: r.mirror, capture });
      return true;
    } catch (err) {
      log?.warn?.(`camera render: ${err && err.message}`);
      return false;
    }
  }

  function loop() {
    frameReq = null;
    if (!running) return;
    render();
    frameReq = raf ? raf(loop) : null;
  }

  return {
    canvas,
    attach(cam) { camera = cam; },
    setDecorator(fn) { decorator = typeof fn === 'function' ? fn : null; },
    render,
    start() {
      if (running || destroyed) return;
      running = true;
      loop();
    },
    stop() {
      running = false;
      if (frameReq !== null && caf) caf(frameReq);
      frameReq = null;
    },
    async capture() {
      if (!render(true)) throw new Error('no camera frame to capture');
      const { jpeg, quality } = await encode(canvas);
      return { jpeg, quality };
    },
    destroy() {
      this.stop();
      destroyed = true;
      canvas.remove?.();
    },
  };
}
