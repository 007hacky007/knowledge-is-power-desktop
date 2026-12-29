// Selfie: front camera, square, inside a round frame in the avatar's colour.
// Use calls game.actions.profilePhoto. Without a camera a placeholder
// portrait (initial on a colour) is offered. The character's mask is described
// in js/camera/README.md.

import { createCameraView } from '../components/camera-view.js';
import { avatarColour, rgb } from '../components/kip-logic.js';

export function mount(ctx, view) {
  const { h, game, i18n } = ctx;
  const d = (view && view.data) || {};
  const profile = (game.state && game.state.profile) || {};
  const title = h('h2', { class: 'title', text: i18n.t('AvatarSelectTakeASelfieInstruction') });
  const cam = createCameraView(ctx, {
    avatarId: d.avatarId || '',
    colour: rgb(avatarColour(d.avatarId)),
    facing: d.facing || 'user',
    placeholderName: profile.name || '',
  });
  const root = h('div', { class: 'stack selfie-screen' }, title, cam.el);
  ctx.el.appendChild(root);
  return {
    update() {},
    unmount() {
      cam.destroy();
      root.remove();
    },
  };
}

export const demos = [{ variant: '', data: { avatarId: 'SPACEMAN', facing: 'user' } }];
