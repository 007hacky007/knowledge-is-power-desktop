import { test } from 'node:test';
import assert from 'node:assert/strict';
import {
  displayText, tr, cssUrl, artUrl,
} from '../../js/ui/components/play-util.js';

test('displayText renders game strings as plain text', () => {
  assert.equal(displayText('WHO IS\nTHE BEST?'), 'WHO IS\nTHE BEST?');
  assert.equal(displayText(null), '');
  assert.equal(displayText(undefined), '');
  assert.equal(displayText(7), '7');
  assert.equal(displayText('<b>x</b>'), '<b>x</b>', 'markup is not interpreted, only shown');
});

test('tr uses i18n when it has the key, else the fallback', () => {
  const i18n = { has: (k) => k === 'A', t: (k, ...a) => `T:${k}:${a.join(',')}` };
  assert.equal(tr(i18n, 'A', 'fb', 1), 'T:A:1');
  assert.equal(tr(i18n, 'B', 'fb'), 'fb');
  assert.equal(tr(null, 'B', 'fb'), 'fb');
  const noHas = { t: (k) => (k === 'A' ? 'yes' : k) };
  assert.equal(tr(noHas, 'A', 'fb'), 'yes');
  assert.equal(tr(noHas, 'B', 'fb'), 'fb', 't returning the key means missing');
  const throws = { has: () => { throw new Error('x'); }, t: () => 'z' };
  assert.equal(tr(throws, 'A', 'fb'), 'fb');
});

test('cssUrl quotes and escapes', () => {
  assert.equal(cssUrl('art/ui/a.png'), 'url("art/ui/a.png")');
  assert.equal(cssUrl('a"b\\c\nd'), 'url("a\\"b\\\\c\\a d")');
  assert.equal(cssUrl(''), 'none');
  assert.equal(cssUrl(null), 'none');
});

test('artUrl returns null in neutral mode or when unknown', () => {
  assert.equal(artUrl(null, 'ui.textCard'), null);
  assert.equal(artUrl({ mode: 'neutral', url: () => 'x' }, 'ui.textCard'), null);
  const assets = { mode: 'art', url: (k) => (k === 'ui.textCard' ? 'art/ui/TextEntryCard.png' : null) };
  assert.equal(artUrl(assets, 'ui.textCard'), 'art/ui/TextEntryCard.png');
  const short = { mode: 'art', url: (k) => (k === 'textCard' ? 'art/ui/t.png' : null) };
  assert.equal(artUrl(short, 'ui.textCard'), 'art/ui/t.png');
  const viaManifest = { mode: 'art', url: () => null, manifest: { ui: { textCard: 'art/ui/m.png' } } };
  assert.equal(artUrl(viaManifest, 'ui.textCard'), 'art/ui/m.png');
  const broken = { mode: 'art', url: () => { throw new Error('x'); } };
  assert.equal(artUrl(broken, 'ui.textCard'), null);
});
