// Linking: two columns, tap (or drag from) one item on each side to link
// them. A window of five pairs is shown at a time and refills as links are
// made. Each link is reported at once; the machine submits when everything
// is linked or the countdown ends (the game never asks).

import { linkWindow, shuffled, seededRandom, hashString } from '../components/kip-logic.js';
import { createCountdown } from '../components/kip-ui.js';

const PAIRS = [
  ['Ninety Nine', '_____ Red Balloons'], ['Seven', '_____ Nation Army'], ['Two', '_____ Become One'],
  ['Fifty', '_____ Ways to Leave Your Lover'], ['Nine', '_____ to Five'], ['Three', '_____ Little Birds'],
  ['One', '_____ Way or Another'],
];
function demoItems() {
  const items = [];
  PAIRS.forEach(([a, b], i) => {
    items.push({ index: 2 * i, text: a, side: 'a', match: 2 * i + 1 });
    items.push({ index: 2 * i + 1, text: b, side: 'b', match: 2 * i });
  });
  return items;
}

export const demos = [
  { variant: '', data: { question: 'Link the number to the song title', items: demoItems(), links: [], startedAt: 0, duration: 35 } },
  { variant: 'some-linked', data: { question: 'Link the number to the song title', items: demoItems(), links: [{ from: 0, to: 1 }, { from: 2, to: 5 }], startedAt: 0, duration: 35 } },
];

export function mount(ctx, view) {
  const { h, i18n, el, game, sound } = ctx;
  const t = (k, ...a) => i18n.t(k, ...a);
  let countdown = null;
  let data = {};
  let links = [];
  let selected = null; // item index
  let flash = null; // { a, b, correct }
  let flashTimer = null;
  let order = new Map();
  const colA = h('div', { class: 'link-col link-a' });
  const colB = h('div', { class: 'link-col link-b' });
  const counter = h('p', { class: 'pill link-counter', testid: 'link-counter' });

  function clean() {
    if (countdown) countdown.stop();
    countdown = null;
    if (flashTimer !== null) globalThis.clearTimeout(flashTimer);
    flashTimer = null;
    while (el.firstChild) el.removeChild(el.firstChild);
  }

  function makeLink(i, j) {
    const a = data.items[i];
    const b = data.items[j];
    if (!a || !b || a.side === b.side) return;
    const correct = game.actions.link(i, j);
    links = [...links, { from: a.side === 'a' ? i : j, to: a.side === 'a' ? j : i }];
    flash = { a: i, b: j, correct: correct === true };
    sound.play(correct === true ? 'CONFIRM_BUTTON_CLICKED' : 'BACK_BUTTON_CLICKED');
    selected = null;
    render();
    if (flashTimer !== null) globalThis.clearTimeout(flashTimer);
    flashTimer = globalThis.setTimeout(() => { flashTimer = null; flash = null; render(); }, 450);
  }

  function tap(item) {
    if (selected === null || data.items[selected].side === item.side) {
      selected = selected === item.index ? null : item.index;
      for (const col of [colA, colB]) {
        for (const c of col.childNodes) c.classList.toggle('is-selected', String(selected) === c.dataset.index);
      }
      return;
    }
    makeLink(selected, item.index);
  }

  function tile(item) {
    const flashing = flash && (flash.a === item.index || flash.b === item.index);
    const b = h('button', {
      class: ['link-item', selected === item.index ? 'is-selected' : '', flashing ? (flash.correct ? 'is-right' : 'is-wrong') : ''].filter(Boolean),
      testid: `link-${item.index}`,
      type: 'button',
    }, h('span', { class: 'game-text', text: item.text }));
    b.dataset.index = String(item.index);
    b.addEventListener('pointerdown', () => {
      if (selected !== item.index) tap(item);
    });
    b.addEventListener('pointerup', (ev) => {
      // a drag from one side ends over an item of the other side
      const doc = globalThis.document;
      const target = doc && doc.elementFromPoint ? doc.elementFromPoint(ev.clientX, ev.clientY) : null;
      const other = target && target.closest ? target.closest('.link-item') : null;
      if (other && other !== b && selected !== null) {
        const j = Number(other.dataset.index);
        if (data.items[j] && data.items[j].side !== data.items[selected].side) makeLink(selected, j);
      }
    });
    return b;
  }

  function render() {
    const items = data.items || [];
    const shown = linkWindow(items, flash ? links.slice(0, -1) : links);
    while (colA.firstChild) colA.removeChild(colA.firstChild);
    while (colB.firstChild) colB.removeChild(colB.firstChild);
    for (const x of shown.left) colA.appendChild(tile(x));
    const right = shown.right.slice().sort((p, q) => (order.get(p.index) || 0) - (order.get(q.index) || 0));
    for (const y of right) colB.appendChild(tile(y));
    counter.textContent = t('LinkingAndSortingCounterLabel', Math.max(0, shown.remaining - (flash ? 1 : 0)));
  }

  function update(v) {
    clean();
    data = (v && v.data) || {};
    links = Array.isArray(data.links) ? data.links.slice() : [];
    selected = null;
    flash = null;
    const random = seededRandom(hashString(String(data.question) + data.startedAt));
    order = new Map(shuffled((data.items || []).map((i) => i.index), random).map((idx, k) => [idx, k]));
    countdown = createCountdown(ctx, { startedAt: data.startedAt, duration: data.duration });
    el.appendChild(h('div', { class: 'stack linking' },
      countdown.el,
      h('p', { class: 'question game-text q-m', testid: 'question', text: data.question || '' }),
      h('div', { class: 'link-cols' }, colA, colB),
      h('div', { class: 'row center' }, counter),
      h('p', { class: 'small center-text', text: t('TutorialHintLinking') })));
    render();
  }
  update(view);
  return { update, unmount: clean };
}
