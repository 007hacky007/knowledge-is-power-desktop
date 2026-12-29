import test from 'node:test';
import assert from 'node:assert/strict';
import { installFakeDom, findTestId, allTestIds, fire, tick } from './fakedom.mjs';
import { h } from '../../js/util/dom.js';
import { createIcon } from '../../js/ui/icons.js';
import { EN } from '../../js/i18n/en.js';
import { formatText } from '../../js/i18n/i18n.js';
import * as connect from '../../js/ui/screens/connect.js';
import * as joined from '../../js/ui/screens/joined.js';
import * as name from '../../js/ui/screens/name.js';
import * as avatar from '../../js/ui/screens/avatar.js';
import * as confirm from '../../js/ui/screens/confirm.js';
import * as holding from '../../js/ui/screens/holding.js';
import * as cont from '../../js/ui/screens/continue.js';
import * as category from '../../js/ui/screens/category.js';
import * as powerplay from '../../js/ui/screens/powerplay.js';
import * as trivia from '../../js/ui/screens/trivia.js';
import * as linking from '../../js/ui/screens/linking.js';
import * as sorting from '../../js/ui/screens/sorting.js';
import * as guesstimate from '../../js/ui/screens/guesstimate.js';
import * as endgame from '../../js/ui/screens/endgame.js';
import * as popup from '../../js/ui/overlays/popup.js';
import * as pause from '../../js/ui/overlays/pause.js';
import * as reconnecting from '../../js/ui/overlays/reconnecting.js';
import * as badconnection from '../../js/ui/overlays/badconnection.js';

const t = (k, ...a) => formatText(EN[k] ?? k, a);
const i18n = { lang: 'en', locale: 'en-US', dir: 'ltr', t, has: (k) => k in EN, addFallback() {} };
const neutral = { mode: 'neutral', url: () => null, sprite: () => null, applySprite: () => false, card: () => null, scenario: () => null, logo: () => null, sound: () => null };
const sound = { played: [], unlocked: false, unlock() { this.unlocked = true; }, play(e) { this.played.push(e); } };
const log = { debug() {}, info() {}, warn() {}, error() {} };

function fakeGame() {
  const calls = [];
  const listeners = {};
  return {
    calls,
    state: { profile: { name: 'Alex' }, connected: true },
    resources: {
      urls: {},
      url(g) { return this.urls[g] || null; },
      on(ev, fn) { listeners[ev] = fn; return () => { delete listeners[ev]; }; },
      fire(g) { listeners.added && listeners.added(g); },
    },
    actions: new Proxy({}, { get: (_, n) => (...a) => { calls.push([n, ...a]); return Promise.resolve(); } }),
  };
}

function ctxFor(document, extra = {}) {
  const el = document.createElement('section');
  document.body.appendChild(el);
  return { el, game: fakeGame(), media: null, i18n, assets: neutral, h, icon: (n) => createIcon(n), log, sound, overlay: { open() {}, close() {} }, ...extra };
}

const SCREENS = [connect, joined, avatar, name, confirm, holding, cont, category, powerplay, trivia, linking, sorting, guesstimate, endgame];

test('every demo of every screen mounts, updates and unmounts', () => {
  for (const mod of SCREENS) {
    for (const demo of mod.demos) {
      const document = installFakeDom();
      const ctx = ctxFor(document);
      const view = { screen: 'x', variant: demo.variant, data: demo.data, seq: 1 };
      const inst = mod.mount(ctx, view);
      assert.equal(typeof inst.update, 'function');
      inst.update(view);
      inst.unmount();
    }
  }
});

test('connect: PLAY asks for the camera first, then plays, even when refused', async () => {
  for (const outcome of ['granted', 'denied', 'throws', 'nomedia']) {
    const document = installFakeDom();
    const order = [];
    const media = outcome === 'nomedia' ? null : {
      camera: {
        requestPermission() {
          order.push('perm');
          if (outcome === 'throws') return Promise.reject(Object.assign(new Error('x'), { name: 'NotAllowedError' }));
          return Promise.resolve(outcome === 'granted');
        },
      },
    };
    const ctx = ctxFor(document, { media });
    ctx.game.actions = { play() { order.push('play'); return Promise.resolve(); } };
    connect.mount(ctx, { screen: 'connect', data: { state: 'ready' } });
    const btn = findTestId(ctx.el, 'connect-play');
    assert.equal(btn.textContent, EN.JoinPS4ButtonLabel);
    fire(btn, 'click');
    fire(btn, 'click'); // double tap is ignored
    for (let i = 0; i < 5; i++) await tick();
    assert.deepEqual(order, outcome === 'nomedia' ? ['play'] : ['perm', 'play'], outcome);
  }
});

test('connect: PLAY unlocks sounds', async () => {
  const document = installFakeDom();
  const snd = { unlocked: false, unlock() { this.unlocked = true; }, play() {} };
  const ctx = ctxFor(document, { sound: snd });
  connect.mount(ctx, { screen: 'connect', data: { state: 'ready' } });
  fire(findTestId(ctx.el, 'connect-play'), 'click');
  assert.equal(snd.unlocked, true);
});

test('connect: states', () => {
  const document = installFakeDom();
  const ctx = ctxFor(document);
  const inst = connect.mount(ctx, { screen: 'connect', data: { state: 'noparams' } });
  const btn = findTestId(ctx.el, 'connect-play');
  assert.equal(btn.hidden, true);
  assert.ok(ctx.el.textContent.includes(EN['port.scanQr']));
  inst.update({ screen: 'connect', data: { state: 'connecting' } });
  assert.equal(btn.hidden, false);
  assert.equal(btn.disabled, true);
  assert.ok(ctx.el.textContent.includes(EN['port.connecting']));
  inst.update({ screen: 'connect', data: { state: 'waiting' } });
  assert.ok(ctx.el.textContent.includes(EN['port.waiting']));
  inst.update({ screen: 'connect', data: { state: 'idle' } });
  assert.equal(btn.disabled, false);
  assert.equal(btn.textContent, EN['port.rejoin']);
});

test('name: limited to 12 code points, trimmed', () => {
  const document = installFakeDom();
  const ctx = ctxFor(document);
  name.mount(ctx, { screen: 'name', data: { name: '', maxLength: 12 } });
  const input = findTestId(ctx.el, 'name-input');
  const next = findTestId(ctx.el, 'name-next');
  assert.equal(next.disabled, true);
  input.value = '   ';
  fire(input, 'input');
  assert.equal(next.disabled, true);
  input.value = '\u{1F600}bcdefghijk\u{1F601}mn';
  fire(input, 'input');
  assert.equal(Array.from(input.value).length, 12);
  input.value = ' Robin ';
  fire(input, 'input');
  fire(next, 'click');
  fire(next, 'click');
  assert.deepEqual(ctx.game.calls, [['profileName', 'Robin']]);
});

test('avatar: eight tiles, taken ones disabled, tap asks the game', () => {
  const document = installFakeDom();
  const ctx = ctxFor(document);
  const inst = avatar.mount(ctx, { screen: 'avatar', data: avatar.demos[0].data });
  const ids = allTestIds(ctx.el).filter((x) => x.startsWith('avatar-') && x !== 'avatar-prev' && x !== 'avatar-next');
  assert.equal(ids.length, 8);
  assert.equal(findTestId(ctx.el, 'avatar-GOFF').disabled, true);
  fire(findTestId(ctx.el, 'avatar-GOFF'), 'click');
  fire(findTestId(ctx.el, 'avatar-SPACEMAN'), 'click');
  assert.deepEqual(ctx.game.calls, [['pickAvatar', 'SPACEMAN']]);
  inst.update({ screen: 'avatar', data: avatar.demos[1].data });
  assert.equal(findTestId(ctx.el, 'avatar-COWGIRL').disabled, true, 'all wait while a request is pending');
  assert.ok(ctx.el.textContent.includes(EN.AvatarSelectRequestingMessage));
  inst.update({ screen: 'avatar', data: avatar.demos[2].data });
  assert.ok(ctx.el.textContent.includes(EN.AvatarSelectCharacterAlreadyTakenInstruction));
});

test('confirm: edit buttons and confirm', () => {
  const document = installFakeDom();
  const ctx = ctxFor(document);
  confirm.mount(ctx, { screen: 'confirm', data: { name: 'Alex', avatarId: 'GOFF', portraitUrl: 'blob:x' } });
  assert.ok(ctx.el.textContent.includes('Alex'));
  assert.ok(ctx.el.textContent.includes(EN['port.avatar.GOFF']));
  fire(findTestId(ctx.el, 'profile-edit-avatar'), 'click');
  fire(findTestId(ctx.el, 'profile-edit-photo'), 'click');
  fire(findTestId(ctx.el, 'profile-edit-name'), 'click');
  fire(findTestId(ctx.el, 'profile-confirm'), 'click');
  fire(findTestId(ctx.el, 'profile-confirm'), 'click');
  assert.deepEqual(ctx.game.calls, [['profileEdit', 'avatar'], ['profileEdit', 'photo'], ['profileEdit', 'name'], ['profileConfirm']]);
});

test('holding: every variant', () => {
  const c = (v, d) => holding.holdingContent(v, d, t);
  assert.equal(c('look-at-tv').title, EN.LookAtTvInstruction);
  assert.equal(c('get-ready').title, EN.GetReadyInstruction);
  assert.equal(c('wait').title, EN.WaitForOtherPlayersInstruction);
  assert.equal(c('sent').title, EN['port.sent']);
  assert.equal(c('rejoin').body, EN.WaitForNextQuestionInstruction);
  assert.equal(c('custom', { text: 'a\nb' }).body, 'a\nb');
  assert.equal(c('blank').title, '');
  const document = installFakeDom();
  const ctx = ctxFor(document);
  const inst = holding.mount(ctx, { screen: 'holding', variant: 'custom', data: { text: '<b>x</b>' } });
  assert.ok(ctx.el.textContent.includes('<b>x</b>'));
  inst.update({ screen: 'holding', variant: 'look-at-tv', data: {} });
  assert.ok(ctx.el.textContent.includes(EN.LookAtTvInstruction));
  assert.ok(!ctx.el.textContent.includes('<b>x</b>'));
});

test('continue: tap once', () => {
  const document = installFakeDom();
  const ctx = ctxFor(document);
  const inst = cont.mount(ctx, { screen: 'continue', variant: 'continue', data: {} });
  const b = findTestId(ctx.el, 'continue');
  fire(b, 'click');
  fire(b, 'click');
  assert.deepEqual(ctx.game.calls, [['continuePressed']]);
  inst.update({ screen: 'continue', variant: 'start', data: {} });
  assert.equal(findTestId(ctx.el, 'continue'), null);
  assert.ok(findTestId(ctx.el, 'start'));
  inst.unmount();
});

test('continue: ring offset', () => {
  assert.equal(cont.ringOffset(0), cont.RING_LENGTH);
  assert.equal(cont.ringOffset(1), 0);
  assert.ok(Math.abs(cont.ringOffset(0.5) - cont.RING_LENGTH / 2) < 1e-9);
  assert.equal(cont.ringOffset(7), 0);
  assert.equal(cont.HOLD_MS, 2000);
});

test('popup: keys for every reason', () => {
  for (const r of popup.REASONS) {
    for (const rc of [false, true]) {
      const c = popup.popupContent(r, rc);
      for (const k of [c.title, c.body, c.close, c.reconnect]) if (k) assert.equal(typeof EN[k], 'string', `${r} ${k}`);
    }
  }
  assert.equal(popup.popupContent('failed', true).reconnect, 'DisconnectedPopup_Reconnect');
  assert.equal(popup.popupContent('failed', false).reconnect, null);
  assert.equal(popup.popupContent('failed', false).body, 'ConnectionFailedPopupMessage');
  assert.equal(popup.popupContent('replaced', false).reconnect, 'port.reconnect');
  assert.equal(popup.popupContent('nogame', false).title, 'ConnectionWarning_NoGameMessage');
});

test('popup overlay renders test ids and reason', () => {
  const document = installFakeDom();
  const ctx = ctxFor(document);
  const inst = popup.mount(ctx, { reason: 'gamefull', reconnect: false });
  const p = findTestId(ctx.el, 'popup');
  assert.equal(p.getAttribute('data-reason'), 'gamefull');
  assert.equal(findTestId(ctx.el, 'popup-reconnect'), null);
  assert.ok(findTestId(ctx.el, 'popup-close'));
  inst.update({ reason: 'failed', reconnect: true });
  assert.equal(p.getAttribute('data-reason'), 'failed');
  fire(findTestId(ctx.el, 'popup-reconnect'), 'click');
  fire(findTestId(ctx.el, 'popup-close'), 'click');
  assert.deepEqual(ctx.game.calls.map((c) => c[0]), ['reconnect', 'dismissPopup']);
});

test('simple overlays mount', () => {
  for (const mod of [pause, reconnecting, badconnection]) {
    const document = installFakeDom();
    const ctx = ctxFor(document);
    mod.mount(ctx, {});
    assert.ok(ctx.el.textContent.length > 0);
  }
});

test('test ids are present', () => {
  const document = installFakeDom();
  const ids = (mod, view) => { const ctx = ctxFor(document); mod.mount(ctx, view); return allTestIds(ctx.el); };
  assert.ok(ids(connect, { data: { state: 'ready' } }).includes('connect-play'));
  assert.deepEqual(ids(name, { data: {} }).sort(), ['name-input', 'name-next']);
  assert.deepEqual(ids(confirm, { data: { name: 'a', avatarId: 'GOFF' } }).sort(), ['profile-confirm', 'profile-edit-avatar', 'profile-edit-name', 'profile-edit-photo', 'profile-portrait']);
  assert.deepEqual(ids(cont, { variant: 'continue', data: {} }), ['continue']);
  assert.deepEqual(ids(cont, { variant: 'start', data: {} }), ['start']);
});

test('icons: neutral SVG and art sprite crop', () => {
  installFakeDom();
  const n = createIcon('camera');
  assert.equal(n.getAttribute('viewBox'), '0 0 24 24');
  assert.ok(n.childNodes.length >= 2);
  const art = { mode: 'art', sprite: (name) => (name === 'icon_camera' ? { url: 'art/gui/atlas.png', x: 10, y: 20, w: 30, h: 40, sheetW: 2048, sheetH: 2048 } : null) };
  const a = createIcon('camera', { assets: art });
  assert.equal(a.getAttribute('viewBox'), '0 0 30 40');
  const crop = a.childNodes[0];
  assert.equal(crop.getAttribute('viewBox'), '10 20 30 40');
  assert.equal(crop.childNodes[0].getAttribute('href'), 'art/gui/atlas.png');
  const fallback = createIcon('pause', { assets: art });
  assert.equal(fallback.getAttribute('viewBox'), '0 0 24 24');
});

const mountDemo = (mod, variant) => {
  const document = installFakeDom();
  const ctx = ctxFor(document);
  const demo = mod.demos.find((d) => d.variant === variant) || mod.demos[0];
  const inst = mod.mount(ctx, { screen: 'x', variant: demo.variant, data: demo.data, seq: 1 });
  return { ctx, inst, calls: ctx.game.calls };
};

test('category: doors can be tapped at once, Power Pick is a tap', () => {
  let { ctx, inst, calls } = mountDemo(category, 'choose');
  fire(findTestId(ctx.el, 'category-2'), 'click');
  assert.deepEqual(calls, [['chooseCategory', 2]]);
  inst.unmount();
  ({ ctx, inst, calls } = mountDemo(category, 'pick'));
  fire(findTestId(ctx.el, 'category-2'), 'click');
  assert.deepEqual(calls, [['chooseCategory', 2]]);
  inst.unmount();
  ({ ctx, inst, calls } = mountDemo(category, 'sent'));
  fire(findTestId(ctx.el, 'category-2'), 'click');
  assert.deepEqual(calls, []);
  inst.unmount();
  ({ ctx, inst, calls } = mountDemo(category, 'override'));
  fire(findTestId(ctx.el, 'power-pick'), 'click');
  fire(findTestId(ctx.el, 'power-pick'), 'click');
  assert.deepEqual(calls, [['powerPick']]);
  assert.equal(findTestId(ctx.el, 'chosen-topic').textContent, 'The World Today');
  inst.unmount();
  ({ ctx, inst } = mountDemo(category, 'rejected'));
  assert.equal(findTestId(ctx.el, 'override-result').textContent, formatText(EN.OverruleRejectedLabel, ['Sam']));
  inst.unmount();
});

test('power play: fixed targets send at once, chosen targets open the list', () => {
  const { ctx, inst, calls } = mountDemo(powerplay, 'pick');
  fire(findTestId(ctx.el, 'power-2'), 'click');
  assert.deepEqual(calls, [['choosePowerPlay', 2, [0, 1, 2, 3]]]);
  fire(findTestId(ctx.el, 'power-0'), 'click');
  assert.equal(findTestId(ctx.el, 'target-1'), null, 'own slot is not offered');
  fire(findTestId(ctx.el, 'target-3'), 'click');
  assert.deepEqual(calls[1], ['choosePowerPlay', 0, [3]]);
  inst.unmount();
});

test('trivia: ice must be smashed before answering; stats reported', () => {
  const { ctx, inst, calls } = mountDemo(trivia, 'ice');
  const ice = findTestId(ctx.el, 'ice-2');
  fire(findTestId(ctx.el, 'answer-2'), 'click');
  assert.deepEqual(calls, [], 'blocked by ice');
  for (let i = 0; i < 3; i++) fire(ice, 'pointerdown');
  assert.equal(ice.hidden, true);
  fire(findTestId(ctx.el, 'answer-2'), 'click');
  const last = calls[calls.length - 1];
  assert.equal(last[0], 'triviaAnswer');
  assert.equal(last[1], 2);
  assert.deepEqual(last[2].ice, [0, 0, 3, 0]);
  assert.equal(last[2].iceTotal, 3);
  inst.unmount();
});

test('trivia: bombs explode and are counted; final round counts wrong taps', () => {
  let { ctx, inst, calls } = mountDemo(trivia, 'bombs');
  const bomb = findTestId(ctx.el, 'bomb-0');
  fire(bomb, 'pointerdown');
  fire(bomb, 'pointerdown');
  assert.deepEqual(calls.filter((c) => c[0] === 'triviaProgress').map((c) => c[1].bombs), [1]);
  inst.unmount();
  ({ ctx, inst, calls } = mountDemo(trivia, 'final'));
  fire(findTestId(ctx.el, 'answer-0'), 'click');
  fire(findTestId(ctx.el, 'answer-2'), 'click');
  assert.equal(calls[calls.length - 1][0], 'triviaAnswer');
  assert.equal(calls[calls.length - 1][2].wrong, 1);
  assert.ok(ctx.el.textContent.includes(EN.FinaleWrongAnswerHint));
  inst.unmount();
});

test('linking: tap one on each side', () => {
  const { ctx, inst, calls } = mountDemo(linking, '');
  fire(findTestId(ctx.el, 'link-0'), 'pointerdown');
  fire(findTestId(ctx.el, 'link-1'), 'pointerdown');
  assert.deepEqual(calls, [['link', 0, 1]]);
  inst.unmount();
});

test('sorting: buckets sort the current item', () => {
  const { ctx, inst, calls } = mountDemo(sorting, '');
  fire(findTestId(ctx.el, 'bucket-left'), 'click');
  fire(findTestId(ctx.el, 'bucket-right'), 'click');
  assert.deepEqual(calls, [['sortItem', 0, 'left'], ['sortItem', 1, 'right']]);
  assert.equal(findTestId(ctx.el, 'sort-counter').textContent, formatText(EN.LinkingAndSortingCounterLabel, [5]));
  inst.unmount();
});

test('guesstimate: slider and lock in', () => {
  const { ctx, inst, calls } = mountDemo(guesstimate, '');
  const slider = findTestId(ctx.el, 'guess-slider');
  slider.value = '22';
  fire(slider, 'input');
  fire(findTestId(ctx.el, 'guess-submit'), 'click');
  fire(findTestId(ctx.el, 'guess-submit'), 'click');
  assert.deepEqual(calls, [['guessChanged', 22], ['guessSubmit', 22]]);
  assert.equal(guesstimate.formatValue(2.5, 0.5), '2.5');
  inst.unmount();
});

test('end of game fact: closed card opens to the fact or a fallback', () => {
  assert.equal(endgame.factKey(7), 'KFC00007');
  const { ctx, inst } = mountDemo(endgame, 'fact');
  fire(findTestId(ctx.el, 'fact-card'), 'click');
  assert.ok(ctx.el.textContent.includes(formatText(EN['port.factMissing'], [7])));
  inst.unmount();
});

test('avatar carousel: slots, first focus, arrows move the middle', () => {
  const list = avatar.demos[0].data.avatars;
  assert.equal(avatar.firstFocus(list), 0);
  assert.equal(avatar.firstFocus(list.map((a, i) => ({ ...a, available: i > 2, mine: false }))), 3);
  assert.equal(avatar.firstFocus(list.map((a, i) => ({ ...a, mine: i === 5 }))), 5);
  assert.deepEqual(avatar.slotFor(3, 3), { x: 0, scale: 1, hidden: false, z: 10 });
  assert.equal(avatar.slotFor(1, 3).x, -avatar.SLOT_X[2]);
  assert.equal(avatar.slotFor(4, 3).x, avatar.SLOT_X[1]);
  assert.equal(avatar.slotFor(7, 0).hidden, true);
  const document = installFakeDom();
  const ctx = ctxFor(document);
  avatar.mount(ctx, { screen: 'avatar', data: avatar.demos[0].data });
  const centre = () => allTestIds(ctx.el).filter((x) => x.startsWith('avatar-') && x !== 'avatar-prev' && x !== 'avatar-next')
    .find((id) => findTestId(ctx.el, id).classList.contains('is-centre'));
  assert.equal(centre(), 'avatar-COWGIRL');
  assert.equal(findTestId(ctx.el, 'avatar-prev').disabled, true);
  fire(findTestId(ctx.el, 'avatar-next'), 'click');
  fire(findTestId(ctx.el, 'avatar-next'), 'click');
  assert.equal(centre(), 'avatar-HOTDOGMAN');
  fire(findTestId(ctx.el, 'avatar-prev'), 'click');
  assert.equal(centre(), 'avatar-GOFF');
});
