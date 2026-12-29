// Trivia answering: question, four answers, a phone-side countdown and the
// obstacles other players threw at this phone. The game sends only the
// power type and count; the layout is made up here and the stats go back in
// ClientTriviaAnswer:
//   ice (Freeze)      tap each answer's ice until it breaks
//   bombs (Bomb)      tapping one explodes it (counted) and stuns the answers
//   gloop (Paint)     rub it away
//   nibblers (Mask)   letters are missing from the answers
//   and the Double Trouble pairs of the above.
// Final round (variant final): a wrong tap says try again and is counted.

import {
  buildObstacles, createObstacleState, nibble, seededRandom, hashString, powerKeys, powerClass,
} from '../components/kip-logic.js';
import { createCountdown } from '../components/kip-ui.js';
import { answerButton, answerFrame, answerGlow } from '../skin.js';

export const STUN_MS = 1200;

const ANSWERS = [
  { index: 0, text: 'Walt Disney' }, { index: 1, text: 'Cacofonix' },
  { index: 2, text: 'William Shakespeare' }, { index: 3, text: 'Benjamin Button' },
];
const Q = 'Which famous British bard was born in Stratford-upon-Avon in 1564?';
const by = (name, slot = 0) => [{ slot, name, imageGuid: '' }];
const demo = (variant, effects, extra = {}) => ({
  variant, data: { questionId: 'TRV00345', question: Q, answers: ANSWERS, duration: 15, startedAt: 0, effects, final: false, ...extra },
});

export const demos = [
  demo('', []),
  demo('ice', [{ type: 4, count: 1, parts: ['ice'], culprits: by('Sam') }]),
  demo('bombs', [{ type: 5, count: 1, parts: ['bombs'], culprits: by('Kim') }]),
  demo('gloop', [{ type: 7, count: 1, parts: ['gloop'], culprits: by('Robin') }]),
  demo('nibblers', [{ type: 6, count: 1, parts: ['nibblers'], culprits: by('Sam') }]),
  demo('gloop-ice', [{ type: 10, count: 1, parts: ['gloop', 'ice'], culprits: by('Kim') }]),
  demo('ice-bombs', [{ type: 11, count: 1, parts: ['ice', 'bombs'], culprits: by('Sam') }, { type: 5, count: 1, parts: ['bombs'], culprits: by('Robin', 2) }]),
  demo('gloop-nibblers', [{ type: 12, count: 1, parts: ['gloop', 'nibblers'], culprits: by('Robin') }]),
  demo('final', [], { final: true, answers: ANSWERS.map((a) => ({ ...a, correct: a.index === 2 })) }),
  demo('long', [], { question: 'In the classic novel by a famous Victorian author, which character, after a long and very complicated life full of surprising turns, finally says these words?', answers: ANSWERS.map((a) => ({ ...a, text: a.text + ' the Second of Many Names' })) }),
];

export function mount(ctx, view) {
  const { h, i18n, el, game, sound } = ctx;
  const t = (k, ...a) => i18n.t(k, ...a);
  let countdown = null;
  let stunTimer = null;
  let done = false;

  function clean() {
    if (countdown) countdown.stop();
    countdown = null;
    if (stunTimer !== null) globalThis.clearTimeout(stunTimer);
    stunTimer = null;
    while (el.firstChild) el.removeChild(el.firstChild);
  }

  function build(d) {
    done = false;
    const answers = Array.isArray(d.answers) ? d.answers : [];
    const effects = Array.isArray(d.effects) ? d.effects : [];
    const random = seededRandom(hashString(String(d.questionId) + ':' + String(d.startedAt)));
    const layout = buildObstacles(effects, answers.length || 4, random);
    const obstacles = createObstacleState(layout, answers.length || 4);
    let stunned = false;
    const report = () => game.actions.triviaProgress(obstacles.stats());

    countdown = createCountdown(ctx, { startedAt: d.startedAt, duration: d.duration });
    const question = h('p', {
      class: ['question', 'game-text', String(d.question || '').length > 110 ? 'q-s' : String(d.question || '').length > 60 ? 'q-m' : 'q-l'],
      testid: 'question', text: d.question || '',
    });

    const chips = h('div', { class: 'effect-chips' });
    for (const e of effects) {
      const [nameKey] = powerKeys(e.type);
      const names = (e.culprits || []).map((c) => c.name).filter(Boolean).join(', ');
      chips.appendChild(h('span', { class: ['effect-chip', powerClass(e.type)] },
        h('span', { class: 'effect-name', text: t(nameKey) }),
        names ? h('span', { class: 'effect-by', text: t('port.by', names) }) : null));
    }
    chips.hidden = effects.length === 0;

    const hints = [];
    if (layout.ice) hints.push(t('TutorialHintIce'));
    if (layout.gloop) hints.push(t('TutorialHintPaint'));
    if (layout.bombs.length) hints.push(t('BombHintMessage'));
    const hint = h('p', { class: 'small center-text trivia-hint', testid: 'trivia-hint', text: hints.join(' \u2022 ') });
    hint.hidden = hints.length === 0;

    const list = h('div', { class: 'answer-list' });
    const rows = [];

    function refresh() {
      for (const r of rows) {
        const ice = obstacles.ice(r.pos);
        const gl = obstacles.gloop(r.pos);
        r.ice.dataset.layers = String(ice);
        r.ice.hidden = ice === 0;
        r.gloop.dataset.layers = String(gl);
        r.gloop.hidden = gl === 0;
        r.box.classList.toggle('is-blocked', ice > 0 || gl > 0);
        r.btn.disabled = done || stunned || r.wrong;
      }
      list.classList.toggle('is-stunned', stunned);
    }

    function answer(r) {
      if (done || stunned || obstacles.blocked(r.pos) || r.wrong) return;
      if (d.final && r.a.correct === false) {
        r.wrong = true;
        obstacles.wrongTap();
        r.box.classList.add('is-wrong');
        hint.textContent = t('FinaleWrongAnswerHint');
        hint.hidden = false;
        sound.play('BACK_BUTTON_CLICKED');
        report();
        refresh();
        return;
      }
      done = true;
      r.box.classList.add('is-picked');
      answerButton(ctx, r.btn, { on: true });
      answerGlow(ctx, r.box);
      sound.play('CONFIRM_BUTTON_CLICKED');
      refresh();
      game.actions.triviaAnswer(r.a.index, obstacles.stats());
    }

    answers.forEach((a, pos) => {
      const text = layout.nibblers ? nibble(a.text, random) : a.text;
      const ice = h('span', { class: 'ob-ice', testid: `ice-${a.index}`, attrs: { 'aria-hidden': 'true' } });
      const gloop = h('span', { class: 'ob-gloop', testid: `gloop-${a.index}`, attrs: { 'aria-hidden': 'true' } });
      const btn = h('button', { class: 'answer', testid: `answer-${a.index}`, type: 'button' },
        h('span', { class: 'answer-text game-text', text }));
      answerButton(ctx, btn);
      const box = h('div', { class: 'answer-row' }, btn, ice, gloop);
      answerFrame(ctx, box);
      const r = { a, pos, btn, box, ice, gloop, wrong: false };
      rows.push(r);
      btn.addEventListener('click', () => answer(r));
      ice.addEventListener('pointerdown', (ev) => {
        ev.stopPropagation();
        ev.preventDefault?.();
        if (done || obstacles.gloop(pos) > 0) return;
        obstacles.tapIce(pos);
        ice.classList.remove('is-hit');
        void ice.offsetWidth;
        ice.classList.add('is-hit');
        sound.play('GENERIC_BUTTON_CLICKED');
        report();
        refresh();
      });
      let last = null;
      gloop.addEventListener('pointerdown', (ev) => {
        ev.stopPropagation();
        last = { x: ev.clientX, y: ev.clientY };
        try { gloop.setPointerCapture?.(ev.pointerId); } catch { /* fake dom */ }
      });
      gloop.addEventListener('pointermove', (ev) => {
        if (!last || done) return;
        const dist = Math.hypot(ev.clientX - last.x, ev.clientY - last.y);
        last = { x: ev.clientX, y: ev.clientY };
        const before = obstacles.gloop(pos);
        obstacles.wipe(pos, dist);
        gloop.style.opacity = String(Math.max(0.35, 1 - (dist / 600)));
        if (obstacles.gloop(pos) !== before) {
          gloop.style.opacity = '';
          report();
          refresh();
        }
      });
      const up = () => { last = null; gloop.style.opacity = ''; };
      gloop.addEventListener('pointerup', up);
      gloop.addEventListener('pointercancel', up);
      list.appendChild(box);
    });

    for (const b of layout.bombs) {
      const row = rows[b.answer];
      if (!row) continue;
      const bomb = h('button', { class: 'ob-bomb', testid: `bomb-${b.id}`, type: 'button', attrs: { 'aria-label': 'bomb' } }, ctx.icon('bomb'));
      bomb.style.left = `${(b.x * 100).toFixed(1)}%`;
      bomb.style.top = `${(b.y * 100).toFixed(1)}%`;
      bomb.style.animationDelay = `${(-b.x * 2).toFixed(2)}s`;
      bomb.addEventListener('pointerdown', (ev) => {
        ev.stopPropagation();
        ev.preventDefault?.();
        if (done || !obstacles.explode(b.id)) return;
        bomb.classList.add('is-exploded');
        bomb.disabled = true;
        sound.play('BACK_BUTTON_CLICKED');
        stunned = true;
        report();
        refresh();
        if (stunTimer !== null) globalThis.clearTimeout(stunTimer);
        stunTimer = globalThis.setTimeout(() => {
          stunTimer = null;
          stunned = false;
          refresh();
        }, STUN_MS);
      });
      row.box.appendChild(bomb);
    }

    refresh();
    el.appendChild(h('div', { class: ['stack', 'trivia', d.final ? 'is-final' : ''].filter(Boolean) },
      countdown.el, question, chips, list, hint));
  }

  function update(v) {
    clean();
    build((v && v.data) || {});
  }
  update(view);
  return { update, unmount: clean };
}
