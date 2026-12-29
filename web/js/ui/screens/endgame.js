// End of game (action 15) and the end-of-game fact cards (action 32,
// FactNumber N -> text key KFC000NN). The fact texts only exist in the app's
// language files; without them the card says the fact is on the TV.

export const demos = [
  { variant: 'end', data: {} },
  { variant: 'fact', data: { factNumber: 7 } },
];

export function factKey(n) {
  return 'KFC' + String(Math.max(0, Number(n) || 0)).padStart(5, '0');
}

export function mount(ctx, view) {
  const { h, i18n, el, icon, sound } = ctx;
  const box = h('div', { class: 'stack center endgame' });
  el.appendChild(box);
  let open = false;

  function factText(n) {
    const key = factKey(n);
    const has = typeof i18n.has === 'function' ? i18n.has(key) : i18n.t(key) !== key;
    return has ? i18n.t(key) : i18n.t('port.factMissing', n);
  }

  function update(v) {
    const variant = (v && v.variant) || 'end';
    const d = (v && v.data) || {};
    while (box.firstChild) box.removeChild(box.firstChild);
    if (variant !== 'fact') {
      box.append(
        h('div', { class: 'badge-icon big' }, icon('star')),
        h('h2', { class: 'title', text: i18n.t('port.endTitle') }),
        h('p', { class: 'text', text: i18n.t('port.endBody') }));
      return;
    }
    open = false;
    const front = h('div', { class: 'fact-front' }, h('div', { class: 'badge-icon' }, icon('star')), h('p', { class: 'fact-hint', text: i18n.t('PartyGameFactClosedInstruction') }));
    const back = h('p', { class: 'fact-text game-text', text: factText(d.factNumber) });
    const hint = h('p', { class: 'small fact-hint', text: i18n.t('PartyGameFactOpenInstruction') });
    const card = h('button', { class: 'fact-card', testid: 'fact-card', type: 'button' }, front, back, hint);
    back.hidden = true;
    hint.hidden = true;
    card.addEventListener('click', () => {
      open = !open;
      front.hidden = open;
      back.hidden = !open;
      hint.hidden = !open;
      card.classList.toggle('is-open', open);
      sound.play('GENERIC_BUTTON_CLICKED');
    });
    box.append(h('h2', { class: 'title', text: i18n.t('port.factTitle') }), card);
  }
  update(view);
  return { update, unmount() {} };
}
