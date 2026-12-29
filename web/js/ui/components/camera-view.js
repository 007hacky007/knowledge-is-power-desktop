// Selfie camera view: square live feed in a round frame in the avatar's
// colour, flip, shutter, retake, use. Without a live camera (browsers give it
// only to https pages) the phone's own camera app takes the photo, or
// media.placeholderPortrait makes a picture. Browser only.
//
// The character's mask (js/camera/mask.js) is on the live picture when there is
// one: here, or in the small https camera window (media.liveUrl). After the
// photo it can be moved, resized, turned and taken off.

import { createPhotoFlow } from './photo-flow.js';
import { tr } from './play-util.js';
import { button, setShown, setEnabled, jpegUrl, playSound } from './ui-bits.js';
import { attachFlick } from '../flick.js';
import { cameraOwners } from './camera-owner.js';
import { encodeCanvasJpeg } from '../../camera/capture.js';
import { moveAdjust } from '../../camera/mask-fit.js';

const NO_MOVE = { x: 0, y: 0, scale: 1, turn: 0 };

// opts: { avatarId, colour (CSS colour), facing, placeholderName, decorate }
export function createCameraView(ctx, opts) {
  const { h, media, game, i18n, log } = ctx;
  let destroyed = false;
  let stillUrl = null;
  let busy = false;
  let renderer = null;
  const offs = [];
  const owner = cameraOwners.mount();
  let mask = null; // once loaded
  let masked = false; // the photo on screen has a mask to move
  let maskOn = true;
  let adjust = NO_MOVE;
  let encoding = null;

  try {
    renderer = media.createRenderer({ avatarId: opts.avatarId || '', decorate: opts.decorate || ((c) => { if (mask) mask.decorate(c); }) });
  } catch (e) {
    if (log) log.warn('camera renderer failed', String(e && e.message));
  }

  const flow = createPhotoFlow({
    actions: game.actions,
    capture: () => (renderer ? renderer.capture() : Promise.reject(new Error('no renderer'))),
    onError: (e) => { if (log) log.warn('photo capture failed', String(e && e.message)); },
  });

  const live = h('div', { class: 'cam-live' });
  if (renderer && renderer.canvas) {
    renderer.canvas.classList.add('cam-canvas');
    live.appendChild(renderer.canvas);
  }
  const still = h('img', { class: 'cam-still', attrs: { alt: '', draggable: 'false' } });
  still.hidden = true;
  const edit = h('canvas', { class: 'cam-edit', testid: 'mask-edit', attrs: { width: '512', height: '512' } });
  edit.hidden = true;
  const working = h('p', { class: 'cam-working', testid: 'mask-loading', text: tr(i18n, 'port.maskLoading', 'Putting on your mask...') });
  working.hidden = true;
  const flash = h('div', { class: 'cam-flash' });
  const noCamText = h('p', { class: 'cam-nocam-text', text: tr(i18n, 'port.noCamera', 'Take a selfie with your camera') });
  const photo = h('input', { class: 'cam-photo', testid: 'photo-file', attrs: { type: 'file', accept: 'image/*', capture: 'user', 'aria-hidden': 'true', tabindex: '-1' } });
  photo.addEventListener('change', () => usePhoto());
  const photoBtn = button(ctx, {
    testid: 'open-camera', cls: 'btn btn-primary', icon: 'camera',
    label: tr(i18n, 'port.openCamera', 'OPEN CAMERA'), onClick: () => { if (!busy) photo.click(); },
  });
  const noCamBtn = button(ctx, {
    testid: 'no-camera', cls: 'btn', icon: 'person',
    label: tr(i18n, 'port.noCameraUse', 'Use a picture instead'), onClick: () => usePlaceholder(),
  });
  const liveBtn = button(ctx, {
    testid: 'live-camera', cls: 'btn btn-primary', icon: 'camera',
    label: tr(i18n, 'port.liveCamera', 'CAMERA WITH MASK'), onClick: () => useLiveWindow(),
  });
  liveBtn.hidden = !(media.liveUrl && maskFiles());
  if (!liveBtn.hidden) photoBtn.classList.remove('btn-primary');
  const noCam = h('div', { class: 'cam-nocam' }, noCamText, photo);
  noCam.hidden = true;
  const viewport = h('div', { class: 'cam-viewport' }, live, still, edit, noCam, working, flash);
  const frame = h('div', { class: 'cam-frame', testid: 'selfie-frame' }, viewport);
  if (opts.colour) frame.style.setProperty('--avatar-colour', opts.colour);

  const shutter = button(ctx, { testid: 'shutter', cls: 'cam-shutter', icon: 'camera', title: 'Take photo', onClick: () => doShutter() });
  const flipBtn = button(ctx, { testid: 'flip', cls: 'cam-side', icon: 'flip', title: 'Switch camera', onClick: () => doFlip() });
  const spacer = h('span', { class: 'cam-side cam-spacer', attrs: { 'aria-hidden': 'true' } });
  const retake = button(ctx, {
    testid: 'retake', cls: 'btn', icon: 'retake', label: tr(i18n, 'port.retake', 'AGAIN'), onClick: () => doRetake(),
  });
  const use = button(ctx, {
    testid: 'use', cls: 'btn btn-primary', icon: 'check', label: tr(i18n, 'port.confirm', 'DONE'), onClick: () => doUse(),
  });
  const maskBtn = button(ctx, {
    testid: 'mask-toggle', cls: 'btn', icon: 'person', label: tr(i18n, 'port.mask', 'MASK'), onClick: () => { maskOn = !maskOn; redraw(); render(); },
  });
  const maskHint = h('p', { class: 'small cam-hint', text: tr(i18n, 'port.maskHint', 'Drag the mask to move it, use two fingers to resize or turn it') });
  flipBtn.hidden = true;
  const liveBar = h('div', { class: 'cam-bar' }, spacer, shutter, flipBtn);
  const shotBar = h('div', { class: 'cam-bar' }, use, maskBtn, retake);
  const askBar = h('div', { class: 'cam-bar' }, liveBtn, photoBtn, noCamBtn);
  const el = h('div', { class: 'cam' }, frame, liveBar, shotBar, askBar, maskHint);

  offs.push(attachFlick(frame, { onFlick: (dir) => { if (dir === 'up' && flow.state === 'captured' && !masked) doUse(); } }));
  offs.push(flow.on(() => render()));

  function setStill(jpeg) {
    if (stillUrl) { URL.revokeObjectURL(stillUrl); stillUrl = null; }
    if (jpeg) {
      stillUrl = jpegUrl(jpeg);
      still.src = stillUrl;
    } else {
      still.removeAttribute('src');
    }
  }

  function maskFiles() {
    const files = media.maskParts ? media.maskParts(opts.avatarId || '') : null;
    if (files) files.catch(() => {});
    return files;
  }

  // The mask is loaded once, when it is first needed; without it the selfie stays plain.
  let maskJob = null;
  function loadMask() {
    if (!maskJob) {
      maskJob = Promise.resolve(maskFiles() ? media.createMask(opts.avatarId) : null).then((m) => {
        if (destroyed) { if (m) m.destroy(); return null; }
        mask = m;
        return m;
      }).catch((e) => {
        if (log) log.warn('mask failed', String(e && e.message));
        return null;
      });
    }
    return maskJob;
  }

  function redraw() {
    mask.drawPhoto(edit.getContext('2d'), maskOn ? adjust : null);
  }

  // The photo that is sent is the one on screen.
  function saveEdit() {
    encoding = encodeCanvasJpeg(edit).then(({ jpeg }) => { flow.replaceStill(jpeg); })
      .catch((e) => { if (log) log.warn('photo encode failed', String(e && e.message)); });
    return encoding;
  }

  function startEdit() {
    masked = true;
    maskOn = true;
    adjust = NO_MOVE;
    redraw();
  }

  // Fingers (or the mouse and its wheel) on the photo move the mask.
  const fingers = new Map();
  let gesture = null; // { from, adjust }
  const at = (ev) => {
    const r = edit.getBoundingClientRect();
    return [(ev.clientX - r.left) / r.width * 2 - 1, 1 - (ev.clientY - r.top) / r.height * 2];
  };
  const restart = () => { gesture = fingers.size ? { from: [...fingers.values()], adjust } : null; };
  const canMove = () => masked && maskOn && flow.state === 'captured';
  edit.addEventListener('pointerdown', (ev) => {
    if (!canMove() || fingers.size > 1) return;
    try { edit.setPointerCapture(ev.pointerId); } catch { /* ignore */ }
    fingers.set(ev.pointerId, at(ev));
    restart();
  });
  edit.addEventListener('pointermove', (ev) => {
    if (!fingers.has(ev.pointerId) || !canMove()) return;
    fingers.set(ev.pointerId, at(ev));
    adjust = moveAdjust(gesture.adjust, gesture.from, [...fingers.values()]);
    redraw();
  });
  for (const type of ['pointerup', 'pointercancel']) edit.addEventListener(type, (ev) => { if (fingers.delete(ev.pointerId)) restart(); });
  edit.addEventListener('wheel', (ev) => {
    if (!canMove()) return;
    ev.preventDefault();
    adjust = { ...adjust, scale: Math.min(3, Math.max(0.3, adjust.scale * Math.exp(-ev.deltaY / 600))) };
    redraw();
  }, { passive: false });

  function render() {
    if (destroyed) return;
    const c = flow.controls();
    const s = flow.state;
    const showStill = (s === 'captured' || s === 'used') && !!flow.still;
    setShown(still, showStill && !masked);
    setShown(edit, showStill && masked);
    setShown(maskBtn, masked);
    setShown(maskHint, showStill && masked && maskOn);
    maskBtn.setAttribute('aria-pressed', maskOn ? 'true' : 'false');
    maskBtn.classList.toggle('is-off', !maskOn);
    setShown(live, !showStill && s !== 'nocamera');
    setShown(noCam, s === 'nocamera');
    setShown(liveBar, s === 'live' || s === 'capturing');
    setShown(shotBar, s === 'captured' || s === 'used');
    setShown(askBar, s === 'nocamera');
    setEnabled(shutter, c.shutter && !busy);
    setEnabled(flipBtn, c.flip && !busy);
    setEnabled(retake, c.retake);
    setEnabled(use, c.use);
    el.dataset.state = s;
  }

  async function startCamera(facing) {
    if (!renderer) { flow.noCamera(); return; }
    try {
      await media.camera.start(facing || 'user');
      if (destroyed) { owner.settled(media.camera); return; }
      renderer.attach(media.camera);
      renderer.start();
      loadMask();
      setShown(flipBtn, !!media.camera.canFlip);
      setShown(spacer, !media.camera.canFlip);
    } catch (e) {
      if (destroyed) { owner.settled(media.camera); return; }
      if (log) log.warn('camera start failed', String(e && (e.name || e.message)));
      flow.noCamera();
    }
  }

  async function doShutter() {
    if (flow.state !== 'live' || busy) return;
    playSound(ctx, 'camera');
    flash.classList.remove('is-on');
    void flash.offsetWidth; // restart the CSS animation
    flash.classList.add('is-on');
    const ok = await flow.shutter();
    if (destroyed) return;
    if (ok) {
      setStill(flow.still.jpeg);
      if (renderer) renderer.stop();
      if (mask) startEdit(); // mask.plain is the frame just taken
    }
    render();
  }

  function doRetake() {
    if (!flow.retake()) return;
    setStill(null);
    masked = false;
    if (renderer && flow.state === 'live') renderer.start();
    render();
  }

  async function doUse() {
    if (flow.state !== 'captured' || busy) return;
    if (masked) {
      busy = true;
      await saveEdit();
      busy = false;
      if (destroyed) return;
    }
    playSound(ctx, 'confirmSwipe');
    frame.classList.add('is-flicked');
    flow.use();
  }

  async function doFlip() {
    if (busy || !media.camera.canFlip || flow.state !== 'live') return;
    busy = true;
    render();
    try {
      await media.camera.flip();
      if (!destroyed && renderer) renderer.attach(media.camera);
    } catch (e) {
      if (log) log.warn('camera flip failed', String(e && e.message));
    }
    if (destroyed) { owner.settled(media.camera); return; }
    busy = false;
    render();
  }

  function usePlaceholder() {
    return useStill('placeholder portrait', () => media.placeholderPortrait(opts.placeholderName || ''));
  }

  function usePhoto() {
    const file = photo.files && photo.files[0];
    photo.value = ''; // the same photo can be picked again; the file stays readable
    return file ? usePicture(file) : null;
  }

  // A photo without a mask yet (camera app or camera window): put it on, or send the photo plain if that fails.
  function usePicture(file) {
    return useStill('photo', async () => {
      const canvas = await media.photoCanvas(file);
      setShown(working, true);
      const m = await loadMask();
      setShown(working, false);
      if (m && !destroyed) {
        m.setPhoto(canvas);
        startEdit();
      }
      return (await encodeCanvasJpeg(m ? edit : canvas)).jpeg;
    });
  }

  async function useLiveWindow() {
    if (busy) return;
    const colour = opts.colour || '';
    const texts = {
      loading: tr(i18n, 'port.maskLoading', 'Putting on your mask...'),
      denied: tr(i18n, 'port.cameraDenied', 'The camera is blocked. Allow it for this page, or close the page and use OPEN CAMERA'),
      failed: tr(i18n, 'port.cameraFailed', 'The camera is not available. Close this page to go back'),
    };
    try {
      const file = await media.takeLivePhoto(Promise.resolve(maskFiles()).then((parts) => ({ parts, texts, colour, lang: i18n.lang })));
      if (file && !destroyed) await usePicture(file);
    } catch (e) {
      if (log) log.warn('camera window failed', String(e && e.message));
      liveBtn.hidden = true;
      photoBtn.classList.add('btn-primary');
    }
  }

  async function useStill(what, make) {
    if (busy) return;
    busy = true;
    setEnabled(photoBtn, false);
    setEnabled(noCamBtn, false);
    try {
      const jpeg = await make();
      if (destroyed) return;
      if (flow.usePlaceholder(jpeg)) setStill(jpeg);
    } catch (e) {
      if (log) log.warn(`${what} failed`, String(e && e.message));
    }
    busy = false;
    setEnabled(photoBtn, true);
    setEnabled(noCamBtn, true);
    render();
  }

  render();
  if (media.warmMasks) media.warmMasks();
  startCamera(opts.facing);

  return {
    el,
    flow,
    destroy() {
      if (destroyed) return;
      destroyed = true;
      for (const off of offs) { try { off(); } catch { /* ignore */ } }
      flow.destroy();
      if (renderer) {
        try { renderer.stop(); renderer.destroy(); } catch { /* ignore */ }
      }
      owner.unmount(media.camera);
      setStill(null);
      if (mask) mask.destroy();
    },
  };
}
