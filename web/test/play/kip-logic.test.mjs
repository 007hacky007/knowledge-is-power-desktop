import { test } from 'node:test';
import assert from 'node:assert/strict';
import {
  buildObstacles, createObstacleState, nibble, seededRandom, linkWindow, themeVars, inkOn, secondsLeft,
  ICE_LAYERS, GLOOP_LAYERS, BOMBS_PER_ATTACK, WIPE_PX_PER_LAYER, powerKeys,
} from '../../js/ui/components/kip-logic.js';
import { EN } from '../../js/i18n/en.js';

test('obstacle layout from the effects', () => {
  const r = seededRandom(1);
  const none = buildObstacles([], 4, r);
  assert.deepEqual({ ...none, bombs: none.bombs.length }, { ice: 0, gloop: 0, nibblers: false, bombs: 0 });
  const all = buildObstacles([
    { type: 11, count: 1, parts: ['ice', 'bombs'] },
    { type: 5, count: 2, parts: ['bombs'] },
    { type: 12, count: 1, parts: ['gloop', 'nibblers'] },
  ], 4, r);
  assert.equal(all.ice, ICE_LAYERS);
  assert.equal(all.gloop, GLOOP_LAYERS);
  assert.equal(all.nibblers, true);
  assert.equal(all.bombs.length, 3 * BOMBS_PER_ATTACK);
  for (const b of all.bombs) assert.ok(b.answer >= 0 && b.answer < 4 && b.x > 0 && b.x < 1);
});

test('ice: taps break layers; gloop: rubbing clears layers, gloop protects the ice', () => {
  const s = createObstacleState({ ice: 3, gloop: 2, nibblers: false, bombs: [] });
  assert.equal(s.blocked(0), true);
  assert.equal(s.tapIce(0), 3, 'ice under gloop cannot be hit');
  s.wipe(0, WIPE_PX_PER_LAYER - 1);
  assert.equal(s.gloop(0), 2);
  s.wipe(0, WIPE_PX_PER_LAYER * 1.5);
  assert.equal(s.gloop(0), 0);
  s.tapIce(0);
  s.tapIce(0);
  assert.equal(s.tapIce(0), 0);
  assert.equal(s.blocked(0), false);
  s.wipe(2, WIPE_PX_PER_LAYER);
  assert.deepEqual(s.stats(), { bombs: 0, wrong: 0, paintTotal: 2, paint: [2, 0, 1, 0], iceTotal: 3, ice: [3, 0, 0, 0] });
});

test('bombs explode once each and are counted; wrong taps are counted', () => {
  const s = createObstacleState({ ice: 0, gloop: 0, nibblers: false, bombs: [{ id: 0 }, { id: 1 }] });
  assert.equal(s.explode(0), true);
  assert.equal(s.explode(0), false);
  assert.equal(s.explode(7), false);
  s.wrongTap();
  assert.deepEqual(s.stats(), { bombs: 1, wrong: 1, paintTotal: 0, paint: [0, 0, 0, 0], iceTotal: 0, ice: [0, 0, 0, 0] });
});

test('nibblers remove letters but keep the first one and the spaces', () => {
  const out = nibble('William Shakespeare', seededRandom(3));
  assert.equal(out.length, 'William Shakespeare'.length);
  assert.equal(out[0], 'W');
  assert.equal(out[7], ' ');
  assert.equal([...out].filter((c) => c === '_').length, Math.round(17 * 0.4));
});

test('linking window: shown b items are the partners of the shown a items first', () => {
  const items = [];
  for (let i = 0; i < 7; i++) {
    items.push({ index: 2 * i, side: 'a', match: 2 * i + 1 });
    items.push({ index: 2 * i + 1, side: 'b', match: 2 * i });
  }
  let w = linkWindow(items, []);
  assert.deepEqual(w.left.map((x) => x.index), [0, 2, 4, 6, 8]);
  assert.deepEqual(w.right.map((x) => x.index).sort((a, b) => a - b), [1, 3, 5, 7, 9]);
  assert.equal(w.remaining, 7);
  // a wrong link (0 with 3): item 2 lost its partner, 1 is an orphan and must stay visible
  w = linkWindow(items, [{ from: 0, to: 3 }]);
  assert.deepEqual(w.left.map((x) => x.index), [2, 4, 6, 8, 10]);
  assert.ok(w.right.some((x) => x.index === 1));
  assert.equal(w.right.length, 5);
  assert.equal(w.remaining, 6);
});

test('theme variables and ink', () => {
  assert.equal(themeVars(null), null);
  const v = themeVars({ background: [191, 176, 150], primary: [255, 143, 158], secondary: [128, 128, 128] });
  assert.equal(v['--accent'], 'rgb(255, 143, 158)');
  assert.equal(v['--accent-fg'], '#15171f');
  assert.equal(inkOn([20, 20, 120]), '#ffffff');
  assert.equal(secondsLeft(1000, 15, 6000), 10);
  assert.equal(secondsLeft(1000, 15, 99000), 0);
});

test('every power type has texts', () => {
  for (const type of [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 99]) {
    for (const k of powerKeys(type)) if (k) assert.equal(typeof EN[k], 'string', `${type} ${k}`);
  }
});
