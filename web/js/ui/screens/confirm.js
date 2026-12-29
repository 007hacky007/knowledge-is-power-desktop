// Profile confirmation: portrait in the avatar's colour ring, name and
// character, with buttons to change each and to confirm (also by flicking up).

import { attachFlick } from '../flick.js';
import { avatarColour, rgb } from '../components/kip-logic.js';
import { avatarBadge, avatarName } from '../components/kip-ui.js';
import { roundButton } from '../skin.js';
import { cssUrl } from '../../assets/assets.js';

export const demos = [{ variant: '', data: { name: 'Alex', avatarId: 'SCIENTIST', portraitUrl: null } }];

export function mount(ctx, view) {
  const { h, i18n, el, game, sound, icon } = ctx;
  let sent = false;

  const photo = h('div', { class: 'portrait-ring', testid: 'profile-portrait' });
  const nameEl = h('p', { class: 'player-name big-name' });
  const avatarRow = h('div', { class: 'row center avatar-row' });
  const figure = h('div', { class: 'confirm-figure', attrs: { 'aria-hidden': 'true' } });
  const profile = h('div', { class: 'confirm-profile' }, photo, nameEl, avatarRow);

  const editBtn = (testid, label, step, ic) => {
    const b = h('button', { class: 'btn btn-small btn-icon', testid, type: 'button' }, icon(ic), h('span', { text: i18n.t(label) }));
    b.addEventListener('click', () => {
      if (sent) return;
      sound.play('BACK_BUTTON_CLICKED');
      game.actions.profileEdit(step);
    });
    return b;
  };
  const editAvatar = editBtn('profile-edit-avatar', 'port.editAvatar', 'avatar', 'star');
  const editPhoto = editBtn('profile-edit-photo', 'port.editPhoto', 'photo', 'camera');
  const editName = editBtn('profile-edit-name', 'port.editName', 'name', 'person');
  const confirm = h('button', { class: 'btn btn-primary btn-icon', testid: 'profile-confirm', type: 'button' },
    icon('check'), h('span', { text: i18n.t('port.confirm') }));
  if (roundButton(ctx, confirm, { face: '#ffffff', faceSprite: 'circle_160', faceAtlas: 'shared' })) { confirm.classList.add('is-tick'); confirm.lastChild.classList.add('sr-only'); }
  const buttons = [editAvatar, editPhoto, editName, confirm];

  const submit = () => {
    if (sent) return;
    sent = true;
    for (const b of buttons) b.disabled = true;
    sound.play('CONFIRM_PROFILE_CONFIRM_SWISH');
    game.actions.profileConfirm();
  };
  confirm.addEventListener('click', submit);
  const detach = attachFlick(profile, { onFlick: (d) => { if (d === 'up') submit(); } });

  el.appendChild(h('div', { class: 'stack confirm' },
    h('h2', { class: 'title', text: i18n.t('ConfirmProfileTitle') }),
    figure,
    profile,
    h('div', { class: 'row wrap center' }, editAvatar, editPhoto, editName),
    confirm));

  function update(v) {
    const d = (v && v.data) || {};
    photo.style.setProperty('--avatar-colour', rgb(avatarColour(d.avatarId)));
    while (photo.firstChild) photo.removeChild(photo.firstChild);
    if (d.portraitUrl) photo.appendChild(h('img', { class: 'portrait-img', attrs: { src: d.portraitUrl, alt: '' } }));
    else photo.appendChild(h('div', { class: 'portrait-img placeholder' }, icon('person')));
    nameEl.textContent = d.name || '';
    while (avatarRow.firstChild) avatarRow.removeChild(avatarRow.firstChild);
    if (d.avatarId) avatarRow.append(avatarBadge(ctx, d.avatarId, 'small'), h('span', { class: 'avatar-name', text: avatarName(ctx, d.avatarId) }));
    const art = d.avatarId && ctx.assets && ctx.assets.mode === 'art' ? ctx.assets.avatar(d.avatarId, 'outline') : null;
    figure.style.backgroundImage = art ? cssUrl(art) : '';
    figure.hidden = !art;
    sent = false;
    for (const b of buttons) b.disabled = false;
  }
  update(view);
  return { update, unmount() { detach(); } };
}
