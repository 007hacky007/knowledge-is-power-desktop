// Avatar pick: eight characters, availability from ServerAvatarStatusMessage.
// A tap asks the game (request -> response -> confirm in the machine).

import { avatarBadge, avatarName } from '../components/kip-ui.js';

const ALL = ['COWGIRL', 'GOFF', 'HOTDOGMAN', 'LOVER', 'MOUNTAINEER', 'SCIENTIST', 'SPACEMAN', 'MAGICIAN'];
const list = (taken = [], mine = '') => ALL.map((id) => ({ id, available: !taken.includes(id), mine: id === mine }));

export const demos = [
  { variant: '', data: { avatars: list(['GOFF', 'LOVER']), pending: '', taken: '' } },
  { variant: 'pending', data: { avatars: list(['GOFF']), pending: 'SPACEMAN', taken: '' } },
  { variant: 'taken', data: { avatars: list(['GOFF', 'SPACEMAN']), pending: '', taken: 'SPACEMAN' } },
  { variant: 'mine', data: { avatars: list(['GOFF'], 'MAGICIAN'), pending: '', taken: '' } },
];

// Carousel offsets in canvas pixels (the app's 2492x1151 design) and scale per distance from the middle.
export const SLOT_X = [0, 430, 740, 950];
export const SLOT_SCALE = [1, 0.62, 0.46, 0.36];

export function firstFocus(avatars) {
  const mine = avatars.findIndex((a) => a.mine);
  if (mine >= 0) return mine;
  const free = avatars.findIndex((a) => a.available);
  return free >= 0 ? free : 0;
}

// Position of tile i with tile `focus` in the middle: { x, scale, hidden, z }.
export function slotFor(i, focus) {
  const d = i - focus;
  const n = Math.abs(d);
  if (n >= SLOT_X.length) return { x: 0, scale: 0, hidden: true, z: 0 };
  return { x: Math.sign(d) * SLOT_X[n], scale: SLOT_SCALE[n], hidden: false, z: 10 - n };
}

export function mount(ctx, view) {
  const { h, i18n, el, game, sound } = ctx;
  const track = h('div', { class: 'avatar-track' });
  const status = h('p', { class: 'status small avatar-status', attrs: { role: 'status' } });
  const prev = h('button', { class: 'btn btn-icon avatar-arrow avatar-prev', testid: 'avatar-prev', type: 'button', attrs: { 'aria-label': i18n.t('port.back') } }, ctx.icon('chevron-left'));
  const next = h('button', { class: 'btn btn-icon avatar-arrow avatar-next', testid: 'avatar-next', type: 'button', attrs: { 'aria-label': i18n.t('port.next') } }, ctx.icon('chevron-right'));
  const carousel = h('div', { class: 'avatar-carousel' }, prev, track, next);
  el.appendChild(h('div', { class: 'stack avatar-screen' },
    h('h2', { class: 'title', text: i18n.t('AvatarSelectChooseCharacterInstruction') }),
    carousel,
    status));
  let focus = -1;
  let tiles = [];

  function place() {
    tiles.forEach((tile, i) => {
      const s = slotFor(i, focus);
      tile.style.setProperty('--x', String(s.x));
      tile.style.setProperty('--sc', String(s.scale));
      tile.style.zIndex = String(s.z);
      tile.classList.toggle('is-far', s.hidden);
      tile.classList.toggle('is-centre', i === focus);
    });
    prev.disabled = focus <= 0;
    next.disabled = focus >= tiles.length - 1;
  }
  function move(delta) {
    if (!tiles.length) return;
    focus = Math.max(0, Math.min(tiles.length - 1, focus + delta));
    place();
  }
  prev.addEventListener('click', () => move(-1));
  next.addEventListener('click', () => move(1));
  let startX = null;
  carousel.addEventListener('pointerdown', (ev) => { startX = ev.clientX; });
  carousel.addEventListener('pointerup', (ev) => {
    if (startX === null) return;
    const dx = ev.clientX - startX;
    startX = null;
    if (Math.abs(dx) > 40) move(dx < 0 ? 1 : -1);
  });
  carousel.addEventListener('pointercancel', () => { startX = null; });

  function update(v) {
    const d = (v && v.data) || {};
    const avatars = Array.isArray(d.avatars) && d.avatars.length ? d.avatars : list();
    const keep = focus >= 0 && focus < avatars.length ? focus : firstFocus(avatars);
    while (track.firstChild) track.removeChild(track.firstChild);
    tiles = [];
    for (const a of avatars) {
      const pending = d.pending === a.id;
      const btn = h('button', {
        class: ['avatar-tile', a.mine ? 'is-mine' : '', !a.available ? 'is-taken' : '', pending ? 'is-pending' : ''].filter(Boolean),
        testid: `avatar-${a.id}`,
        type: 'button',
        attrs: { 'aria-pressed': a.mine ? 'true' : 'false' },
      },
      avatarBadge(ctx, a.id, 'figure'),
      h('span', { class: 'avatar-name', text: avatarName(ctx, a.id) }),
      !a.available ? h('span', { class: 'avatar-flag', text: i18n.t('AvatarSelectReservedLabel') }) : null);
      btn.disabled = !a.available || !!d.pending;
      btn.addEventListener('click', () => {
        if (btn.disabled) return;
        sound.play('GENERIC_BUTTON_CLICKED');
        game.actions.pickAvatar(a.id);
      });
      tiles.push(btn);
      track.appendChild(btn);
    }
    focus = keep;
    place();
    status.textContent = d.pending ? i18n.t('AvatarSelectRequestingMessage')
      : d.taken ? i18n.t('AvatarSelectCharacterAlreadyTakenInstruction') : '';
    status.classList.toggle('is-error', !!d.taken && !d.pending);
  }
  update(view);
  return { update, unmount() {} };
}
