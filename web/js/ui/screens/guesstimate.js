// Guesstimate (rare): a slider over the question's range, sent once with
// LOCK IN, on the game's request or when the countdown ends.

import { createCountdown } from '../components/kip-ui.js';
import { roundButton } from '../skin.js';

export const demos = [
  { variant: '', data: { question: 'How long is a giraffe tongue?', min: 5, max: 30, interval: 1, unit: 'centimetres', value: 18, startedAt: 0, duration: 20 } },
];

export function formatValue(v, interval) {
  const decimals = interval > 0 && interval < 1 ? Math.min(3, String(interval).split('.')[1]?.length || 1) : 0;
  return Number(v).toFixed(decimals);
}

export function mount(ctx, view) {
  const { h, i18n, el, game, sound } = ctx;
  const t = (k, ...a) => i18n.t(k, ...a);
  let countdown = null;
  let sent = false;

  function clean() {
    if (countdown) countdown.stop();
    countdown = null;
    while (el.firstChild) el.removeChild(el.firstChild);
  }

  function update(v) {
    clean();
    sent = false;
    const d = (v && v.data) || {};
    const interval = d.interval > 0 ? d.interval : 1;
    const value = h('p', { class: 'guess-value', testid: 'guess-value' });
    const unit = h('p', { class: 'small center-text', text: d.unit || '' });
    const slider = h('input', {
      class: 'guess-slider', testid: 'guess-slider', type: 'range',
      attrs: { min: String(d.min), max: String(d.max), step: String(interval), 'aria-label': d.unit || 'value' },
    });
    slider.value = String(d.value);
    const show = () => { value.textContent = formatValue(slider.value, interval); };
    slider.addEventListener('input', () => {
      show();
      game.actions.guessChanged(Number(slider.value));
    });
    const lock = h('button', { class: 'btn btn-primary btn-big', testid: 'guess-submit', type: 'button' });
    if (roundButton(ctx, lock, { face: '#ffffff', faceSprite: 'circle_160', faceAtlas: 'shared' })) {
      lock.classList.add('is-tick');
      lock.append(ctx.icon('check'), h('span', { class: 'sr-only', text: t('port.submit') }));
    } else {
      lock.textContent = t('port.submit');
    }
    lock.addEventListener('click', () => {
      if (sent) return;
      sent = true;
      lock.disabled = true;
      slider.disabled = true;
      sound.play('CONFIRM_BUTTON_CLICKED');
      game.actions.guessSubmit(Number(slider.value));
    });
    countdown = createCountdown(ctx, { startedAt: d.startedAt, duration: d.duration });
    show();
    el.appendChild(h('div', { class: 'stack guesstimate' },
      countdown.el,
      h('p', { class: 'question game-text q-m', testid: 'question', text: d.question || '' }),
      value, unit,
      h('div', { class: 'guess-range' }, h('span', { class: 'small', text: formatValue(d.min, interval) }), slider, h('span', { class: 'small', text: formatValue(d.max, interval) })),
      lock));
  }
  update(view);
  return { update, unmount: clean };
}
