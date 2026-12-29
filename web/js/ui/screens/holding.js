// Holding screens: look-at-tv, get-ready, wait (lobby and waiting for the
// others), sent (own answer is in), rejoin, custom (game text) and blank.
// Game texts are shown with textContent (white-space: pre-line).

export const demos = [
  { variant: 'look-at-tv', data: {} },
  { variant: 'get-ready', data: {} },
  { variant: 'wait', data: {} },
  { variant: 'sent', data: {} },
  { variant: 'rejoin', data: {} },
  { variant: 'custom', data: { text: 'The next round\nis about to start' } },
  { variant: 'blank', data: {} },
];

// What one variant shows: { icon, title, body, dots } with texts resolved.
export function holdingContent(variant, data, t) {
  const d = data || {};
  switch (variant) {
    case 'look-at-tv':
      return { icon: 'tv', title: t('LookAtTvInstruction'), body: '', dots: false };
    case 'get-ready':
      return { icon: 'star', title: t('GetReadyInstruction'), body: '', dots: false };
    case 'wait':
      return { icon: null, title: t('WaitForOtherPlayersInstruction'), body: '', dots: true };
    case 'sent':
      return { icon: 'check', title: t('port.sent'), body: t('WaitForOtherPlayersInstruction'), dots: true };
    case 'rejoin':
      return { icon: 'check', title: t('JoinedGameMessage'), body: t('WaitForNextQuestionInstruction'), dots: true };
    case 'custom':
      return { icon: null, title: '', body: d.text || '', dots: false };
    case 'blank':
      return { icon: null, title: '', body: '', dots: false };
    default:
      return { icon: null, title: d.text || '', body: d.text ? '' : t('port.wait'), dots: true };
  }
}

export function mount(ctx, view) {
  const { h, i18n, el, icon } = ctx;
  const t = (k, ...a) => i18n.t(k, ...a);
  const iconSlot = h('div', { class: 'badge-icon big' });
  const title = h('h2', { class: 'title game-text' });
  const body = h('p', { class: 'text game-text' });
  const dots = h('div', { class: 'dots', attrs: { 'aria-hidden': 'true' } }, h('span'), h('span'), h('span'));
  const box = h('div', { class: 'stack center holding' }, iconSlot, title, body, dots);
  el.appendChild(box);

  function update(v) {
    const variant = (v && v.variant) || 'look-at-tv';
    const c = holdingContent(variant, v && v.data, t);
    while (iconSlot.firstChild) iconSlot.removeChild(iconSlot.firstChild);
    if (c.icon) iconSlot.appendChild(icon(c.icon));
    iconSlot.hidden = !c.icon;
    title.textContent = c.title;
    title.hidden = !c.title;
    body.textContent = c.body;
    body.hidden = !c.body;
    dots.hidden = !c.dots;
    box.dataset.variant = variant;
  }
  update(view);
  return { update, unmount() {} };
}
