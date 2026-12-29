// The live camera with the mask in its own small window. Browsers give the
// camera only to https pages, and the game's page is plain http on the local
// network, so it opens a small https page of ours (live.html), hands it the
// mask directly from window to window, and gets the plain photo back the same
// way. Neither the photo nor the mask goes to a server.

export const READY = 'kip-live-ready';
export const MASK = 'kip-live-mask';
export const PHOTO = 'kip-live-photo';

// The camera page is public, so any website could open it: only the game's page may talk to it. That page comes from an
// address on the local network, or from the same place as the camera page.
export function isGamePage(origin, own) {
  if (origin === own) return true;
  let u;
  try { u = new URL(origin); } catch { return false; }
  if (u.protocol !== 'http:' && u.protocol !== 'https:') return false;
  if (u.hostname === 'localhost') return true;
  const ip = /^(\d{1,3})\.(\d{1,3})\.\d{1,3}\.\d{1,3}$/.exec(u.hostname);
  if (!ip) return false;
  const [a, b] = [Number(ip[1]), Number(ip[2])];
  return a === 10 || a === 127 || (a === 192 && b === 168) || (a === 172 && b >= 16 && b <= 31) || (a === 169 && b === 254);
}

// Call this directly in a tap. setup: promise of { parts, texts, colour }. Resolves with the photo (Blob) or null when
// the window was closed without one; rejects when the window could not be opened.
export function takeLivePhoto(url, setup, { window: win = globalThis } = {}) {
  const origin = new URL(url).origin;
  const child = win.open(url, 'kip-live');
  if (!child) return Promise.reject(new Error('the camera window was blocked'));
  return new Promise((resolve) => {
    const done = (value) => {
      win.removeEventListener('message', onMessage);
      win.clearInterval(timer);
      resolve(value);
    };
    const onMessage = (ev) => {
      if (ev.source !== child || ev.origin !== origin || !ev.data) return;
      if (ev.data.type === READY) {
        Promise.resolve(setup).catch(() => ({})).then((s) => child.postMessage({ type: MASK, ...s }, origin));
      } else if (ev.data.type === PHOTO && ev.data.photo instanceof win.Blob) {
        win.setTimeout(() => { if (!child.closed) child.close(); }, 1500); // normally it closes itself
        done(ev.data.photo);
      }
    };
    win.addEventListener('message', onMessage);
    const timer = win.setInterval(() => { if (child.closed) done(null); }, 500);
  });
}
