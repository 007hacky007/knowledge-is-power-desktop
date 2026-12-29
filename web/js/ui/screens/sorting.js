// Sorting: one item at a time, swiped (or tapped) into the left or right
// bucket. Each item is reported at once; the machine submits when all are
// sorted or the countdown ends (the game never asks).

import { attachFlick } from '../flick.js';
import { createCountdown } from '../components/kip-ui.js';

const ITEMS = ['Ghostbusters', 'Good Will Hunting', 'Groundhog Day', 'Jumanji', 'Lost in Translation', 'Mrs. Doubtfire', 'Hook']
  .map((text, index) => ({ index, text }));

export const demos = [
  { variant: '', data: { question: 'Bill Murray or Robin Williams?', left: { label: 'Bill Murray' }, right: { label: 'Robin Williams' }, items: ITEMS, sorted: [], startedAt: 0, duration: 35 } },
  { variant: 'long', data: { question: 'Was it first written down before or after the year 1500?', left: { label: 'Before the year 1500' }, right: { label: 'After the year 1500' }, items: [{ index: 0, text: 'The Canterbury Tales by Geoffrey Chaucer, a collection of stories' }], sorted: [], startedAt: 0, duration: 35 } },
];

export function mount(ctx, view) {
  const { h, i18n, el, game, sound } = ctx;
  const t = (k, ...a) => i18n.t(k, ...a);
  let countdown = null;
  let data = {};
  let sorted = new Set();
  let detach = null;
  const card = h('div', { class: 'sort-card', testid: 'sort-card' });
  const cardText = h('span', { class: 'game-text sort-text' });
  card.appendChild(cardText);
  const counter = h('p', { class: 'pill', testid: 'sort-counter' });
  const leftBtn = h('button', { class: 'bucket bucket-left', testid: 'bucket-left', type: 'button' });
  const rightBtn = h('button', { class: 'bucket bucket-right', testid: 'bucket-right', type: 'button' });

  function clean() {
    if (countdown) countdown.stop();
    countdown = null;
    if (detach) detach();
    detach = null;
    while (el.firstChild) el.removeChild(el.firstChild);
  }

  function current() {
    return (data.items || []).find((i) => !sorted.has(i.index)) || null;
  }

  function render() {
    const item = current();
    const left = (data.items || []).length - sorted.size;
    cardText.textContent = item ? item.text : '';
    card.classList.toggle('is-long', !!item && Array.from(item.text || '').length > 28);
    card.hidden = !item;
    leftBtn.disabled = !item;
    rightBtn.disabled = !item;
    counter.textContent = t('LinkingAndSortingCounterLabel', left);
  }

  function sort(side) {
    const item = current();
    if (!item) return;
    sorted.add(item.index);
    const ok = game.actions.sortItem(item.index, side);
    sound.play(ok === true ? 'CONFIRM_BUTTON_CLICKED' : 'GENERIC_BUTTON_CLICKED');
    card.classList.remove('fly-left', 'fly-right');
    void card.offsetWidth;
    card.classList.add(side === 'left' ? 'fly-left' : 'fly-right');
    render();
  }

  leftBtn.addEventListener('click', () => sort('left'));
  rightBtn.addEventListener('click', () => sort('right'));

  function update(v) {
    clean();
    data = (v && v.data) || {};
    sorted = new Set((data.sorted || []).map((s) => s.index));
    leftBtn.textContent = (data.left && data.left.label) || t('port.leftBucket');
    rightBtn.textContent = (data.right && data.right.label) || t('port.rightBucket');
    countdown = createCountdown(ctx, { startedAt: data.startedAt, duration: data.duration });
    detach = attachFlick(card, { minDistance: 40, onFlick: (dir) => { if (dir === 'left' || dir === 'right') sort(dir); } });
    el.appendChild(h('div', { class: 'stack sorting' },
      countdown.el,
      h('p', { class: 'question game-text q-m', testid: 'question', text: data.question || '' }),
      h('div', { class: 'sort-stage' }, card),
      h('div', { class: 'row center' }, counter),
      h('div', { class: 'bucket-row' }, leftBtn, rightBtn),
      h('p', { class: 'small center-text', text: t('TutorialHintSorting') })));
    render();
  }
  update(view);
  return { update, unmount: clean };
}
