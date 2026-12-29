// Category select: the four topics as soon as they arrive. A door tapped while
// the host still talks is sent when the game asks, and can be changed until
// then. Then the POWER PICK window (tap the button to force your own topic,
// once per game) and its result.

import { rgb, inkOn } from '../components/kip-logic.js';
import { createCountdown } from '../components/kip-ui.js';
import { cssUrl } from '../../assets/assets.js';

const DOUBLE_TAP_MS = 500; // a second tap on a door must not use up the Power Pick

const CHOICES = [
  { index: 0, text: 'Competitive Sports', colour: [255, 200, 120], type: 8 },
  { index: 1, text: 'Movie Magic', colour: [140, 170, 255], type: 3 },
  { index: 2, text: 'Lucky Dip', colour: [120, 230, 150], type: 7 },
  { index: 3, text: 'The World Today', colour: [255, 120, 120], type: 5 },
];
const base = { choices: CHOICES, canPick: false, sent: false, chosen: -1, startedAt: 0, duration: 0, initial: '', overrideDuration: 0, overrideSent: false, result: '', by: '' };

export const demos = [
  { variant: 'choose', data: { ...base } },
  { variant: 'choose', data: { ...base, canPick: true, duration: 15 } },
  { variant: 'override', data: { ...base, chosen: 1, initial: 'The World Today', overrideDuration: 15, duration: 15 } },
  { variant: 'override', data: { ...base, chosen: 1, initial: 'The World Today', overrideDuration: 15, overrideSent: true, result: 'attempting' } },
  { variant: 'override', data: { ...base, chosen: 1, initial: 'Movie Magic', overrideSent: true, result: 'accepted' } },
  { variant: 'override', data: { ...base, chosen: 1, initial: 'Movie Magic', overrideSent: true, result: 'rejected', by: 'Sam' } },
  { variant: 'override', data: { ...base, chosen: 1, initial: 'Movie Magic', result: 'closed' } },
];
// distinct demo names (the screen picks its layout from the data)
demos[1].variant = 'pick';
demos[3].variant = 'attempting';
demos[4].variant = 'accepted';
demos[5].variant = 'rejected';
demos[6].variant = 'closed';
demos.push({ variant: 'early', data: { ...base, chosen: 2 } }, { variant: 'sent', data: { ...base, chosen: 2, sent: true } });

export function mount(ctx, view) {
  const { h, i18n, el, game, sound } = ctx;
  const t = (k, ...a) => i18n.t(k, ...a);
  let countdown = null;

  function clean() {
    if (countdown) countdown.stop();
    countdown = null;
    while (el.firstChild) el.removeChild(el.firstChild);
  }

  function choose(d) {
    const grid = h('div', { class: 'category-grid' });
    for (const c of d.choices || []) {
      const colour = Array.isArray(c.colour) ? c.colour : [200, 200, 200];
      const btn = h('button', {
        class: ['category-tile', d.chosen === c.index ? 'is-chosen' : '', d.chosen >= 0 && d.chosen !== c.index ? 'is-dim' : ''].filter(Boolean),
        testid: `category-${c.index}`,
        type: 'button',
      }, h('span', { class: 'category-text game-text', text: c.text }));
      const door = ctx.assets && ctx.assets.mode === 'art' ? ctx.assets.door(c.door === undefined ? c.index : c.door) : null;
      if (door) {
        // the app's door, tinted with the category colour, with its gold outline
        const glitter = ctx.assets.door(c.door === undefined ? c.index : c.door, 'glitter');
        btn.classList.add('is-door');
        const body = h('span', { class: 'door-body' }, h('span', { class: 'door-tint' }));
        body.style.backgroundImage = cssUrl(door);
        body.firstChild.style.webkitMaskImage = cssUrl(door);
        body.firstChild.style.maskImage = cssUrl(door);
        body.firstChild.style.backgroundColor = rgb(colour);
        const edge = h('span', { class: 'door-edge' });
        if (glitter) { edge.style.webkitMaskImage = cssUrl(glitter); edge.style.maskImage = cssUrl(glitter); }
        btn.insertBefore(h('span', { class: 'door-art', attrs: { 'aria-hidden': 'true' } }, body, edge), btn.firstChild);
      } else {
        btn.style.background = rgb(colour);
        btn.style.color = inkOn(colour);
      }
      btn.disabled = !!d.sent;
      btn.addEventListener('click', () => {
        if (btn.disabled) return;
        sound.play('GENERIC_BUTTON_CLICKED');
        game.actions.chooseCategory(c.index);
      });
      grid.appendChild(btn);
    }
    const hint = h('p', { class: 'small center-text', text: t('LookAtTvInstruction') });
    hint.hidden = d.canPick || d.sent;
    countdown = createCountdown(ctx, { startedAt: d.startedAt, duration: d.canPick ? d.duration : 0 });
    el.appendChild(h('div', { class: 'stack category' },
      h('h2', { class: 'title', text: t('CategorySelectInstructionLabel') }),
      countdown.el, grid, hint));
  }

  function override(d) {
    const parts = [h('p', { class: 'small caps', text: t('OverruleInstructionLabel') }),
      h('h2', { class: 'title game-text chosen-topic', testid: 'chosen-topic', text: d.initial || '' })];
    const result = d.result;
    if (!result) {
      countdown = createCountdown(ctx, { startedAt: d.startedAt, duration: d.overrideDuration });
      const btn = h('button', { class: 'btn power-pick', testid: 'power-pick', type: 'button' }, h('span', { class: 'power-pick-label', text: t('OverruleButtonLabel') }));
      btn.addEventListener('click', () => {
        if (btn.disabled || (d.startedAt > 0 && Date.now() - d.startedAt < DOUBLE_TAP_MS)) return;
        btn.disabled = true;
        sound.play('START_BUTTON_FULL');
        game.actions.powerPick();
      });
      parts.push(countdown.el, btn, h('p', { class: 'small center-text', text: t('OverruleOnceInstructionLabel') }));
    } else if (result === 'attempting') {
      parts.push(h('div', { class: 'dots', attrs: { 'aria-hidden': 'true' } }, h('span'), h('span'), h('span')),
        h('p', { class: 'text center-text', testid: 'override-result', text: t('OverruleAttemptingLabel') }));
    } else if (result === 'accepted') {
      parts.push(h('p', { class: 'text center-text result-ok', testid: 'override-result', text: t('OverruleAcceptedLabel') }));
    } else if (result === 'rejected') {
      parts.push(h('p', { class: 'text center-text result-bad', testid: 'override-result', text: t('OverruleRejectedLabel', d.by || '') }));
    } else {
      parts.push(h('div', { class: 'badge-icon' }, ctx.icon('tv')), h('p', { class: 'text center-text', text: t('LookAtTvInstruction') }));
    }
    el.appendChild(h('div', { class: 'stack center category override' }, ...parts));
  }

  function update(v) {
    clean();
    const d = (v && v.data) || {};
    if ((v && v.variant === 'override') || d.initial || d.result) override(d);
    else choose(d);
  }
  update(view);
  return { update, unmount: clean };
}
