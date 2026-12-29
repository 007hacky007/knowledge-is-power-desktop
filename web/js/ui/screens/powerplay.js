// Power play choice: up to three power plays (empty slots are not offered),
// then the target(s) when the player picks them. Shown at once, enabled by
// the game's request; the machine picks for the player when the time runs out.

import { TARGET } from '../../net/messages.js';
import { powerKeys, powerClass, powerSprite } from '../components/kip-logic.js';
import { spriteInto, isArt } from '../skin.js';
import { createCountdown, playerFace } from '../components/kip-ui.js';
import { targetIsChosen } from '../../game/machine.js';

const PLAYERS = [
  { slot: 0, name: 'Sam', imageGuid: '', self: false, away: false },
  { slot: 1, name: 'Alex', imageGuid: '', self: true, away: false },
  { slot: 2, name: 'Robin', imageGuid: '', self: false, away: true },
  { slot: 3, name: 'Kim', imageGuid: '', self: false, away: false },
];
const SLOTS = [
  { index: 0, type: 4, target: 2, targets: [0, 2, 3], targetCount: 1, isNew: false },
  { index: 1, type: 5, target: 2, targets: [0, 2, 3], targetCount: 1, isNew: true },
  { index: 2, type: 8, target: 4, targets: [0, 1, 2, 3], targetCount: 4, isNew: false },
];

export const demos = [
  { variant: '', data: { slots: SLOTS, players: PLAYERS, canPick: false, startedAt: 0, duration: 0 } },
  { variant: 'pick', data: { slots: SLOTS, players: PLAYERS, canPick: true, startedAt: 0, duration: 15 } },
  { variant: 'targets', data: { slots: SLOTS, players: PLAYERS, canPick: true, startedAt: 0, duration: 15, openSlot: 1 } },
  { variant: 'double', data: { slots: [{ index: 0, type: 11, target: 7, targets: [0, 2, 3], targetCount: 2, isNew: true }, { index: 1, type: 1, target: 6, targets: [0, 1, 2, 3], targetCount: 1, isNew: false }], players: PLAYERS, canPick: true, startedAt: 0, duration: 15 } },
];

export function mount(ctx, view) {
  const { h, i18n, el, game, sound } = ctx;
  const t = (k, ...a) => i18n.t(k, ...a);
  let countdown = null;
  let data = {};
  let slot = null; // chosen slot while picking targets
  let picked = [];

  function clean() {
    if (countdown) countdown.stop();
    countdown = null;
    while (el.firstChild) el.removeChild(el.firstChild);
  }

  function powerCard(s, onClick) {
    const [nameKey, descKey] = powerKeys(s.type);
    const btn = h('button', { class: ['power-card', powerClass(s.type)], testid: `power-${s.index}`, type: 'button' },
      h('span', { class: 'power-icon', attrs: { 'aria-hidden': 'true' } }),
      h('span', { class: 'power-body' },
        h('span', { class: 'power-name', text: t(nameKey) }),
        h('span', { class: 'power-desc', text: descKey ? t(descKey) : '' })),
      s.isNew ? h('span', { class: 'pill power-new', text: t('PowerPlaySelectNewLabel') }) : null);
    const sprite = powerSprite(s.type);
    if (sprite && isArt(ctx)) {
      // the app's slot: a cream disc with the power's star, ringed by gold glitter
      const icon = btn.firstChild;
      const inner = h('span', { class: 'power-star' });
      const ring = h('span', { class: 'power-ring' });
      icon.append(inner, ring);
      if (spriteInto(ctx, inner, sprite, 'argb')) {
        ctx.assets.paint(ring, 'glitter_circle_550', { tint: '#ffc254', atlas: 'glitter' });
        btn.classList.add('is-art');
      }
    }
    btn.disabled = !onClick;
    if (onClick) btn.addEventListener('click', onClick);
    return btn;
  }

  function send(s, targets) {
    sound.play('CONFIRM_BUTTON_CLICKED');
    game.actions.choosePowerPlay(s.index, targets);
  }

  function pickSlot(s) {
    if (!targetIsChosen(s.target)) {
      send(s, s.targets);
      return;
    }
    slot = s;
    picked = [];
    render();
  }

  function renderTargets() {
    const s = slot;
    const need = Math.max(1, Math.min(s.targetCount, s.targets.length));
    const list = h('div', { class: 'target-list' });
    for (const p of data.players || []) {
      if (!s.targets.includes(p.slot)) continue;
      const on = picked.includes(p.slot);
      const b = h('button', { class: ['target', on ? 'is-on' : '', p.away ? 'is-away' : ''].filter(Boolean), testid: `target-${p.slot}`, type: 'button' },
        playerFace(ctx, p), h('span', { class: 'target-name game-text', text: p.name }),
        p.away ? h('span', { class: 'pill', text: t('PowerPlaySelectAwayLabel') }) : null);
      b.addEventListener('click', () => {
        picked = on ? picked.filter((x) => x !== p.slot) : [...picked, p.slot].slice(-need);
        if (picked.length === need) send(s, picked);
        else render();
      });
      list.appendChild(b);
    }
    const back = h('button', { class: 'btn btn-small', testid: 'target-back', type: 'button', text: t('port.back') });
    back.addEventListener('click', () => { slot = null; render(); });
    el.appendChild(h('div', { class: 'stack powerplay' },
      h('h2', { class: 'title', text: t('PowerPlaySelectTargetInstructionLabel') }),
      countdown.el,
      powerCard(s, null),
      list, back));
  }

  function heading(s) {
    if (s.target === TARGET.All) return t('PowerPlayFlashpointsHeadingLabel');
    if (s.target === TARGET.AllOthers) return t('PowerPlayTargetAllHeadingLabel');
    return '';
  }

  function render() {
    const keep = countdown;
    countdown = null;
    clean();
    countdown = keep && data.canPick ? keep : createCountdown(ctx, { startedAt: data.startedAt, duration: data.canPick ? data.duration : 0 });
    if (slot && data.canPick) {
      renderTargets();
      return;
    }
    const cards = h('div', { class: 'power-list' });
    for (const s of data.slots || []) {
      const card = powerCard(s, data.canPick ? () => pickSlot(s) : null);
      const head = heading(s);
      if (head) card.appendChild(h('span', { class: 'power-head', text: head }));
      cards.appendChild(card);
    }
    const hint = h('p', { class: 'small center-text', text: t('LookAtTvInstruction') });
    hint.hidden = !!data.canPick;
    el.appendChild(h('div', { class: 'stack powerplay' },
      h('h2', { class: 'title', text: t('PowerPlaySelectAbilityInstructionLabel') }),
      countdown.el, cards, hint));
  }

  function update(v) {
    data = (v && v.data) || {};
    // openSlot (demo only) opens a slot's target list at once
    slot = data.canPick && Number.isInteger(data.openSlot) ? (data.slots || []).find((x) => x.index === data.openSlot) || null : null;
    picked = [];
    if (countdown) countdown.stop();
    countdown = null;
    render();
  }
  update(view);
  return { update, unmount: clean };
}
