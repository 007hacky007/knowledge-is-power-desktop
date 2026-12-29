// Knowledge is Power views and outgoing messages (docs/notes/phone-flow.md),
// driven through createGame with a fake transport and a fake clock.

import { test } from 'node:test';
import assert from 'node:assert/strict';

import { createHarness, jpeg, holdingMsg, START } from './harness.mjs';
import { defaultPowerPlay, powerSlotsOf, targetIsChosen, TIMING } from '../../js/game/machine.js';
import { themeOf } from '../../js/game/state.js';
import { createMemoryBackend } from '../../js/util/storage.js';
import { flush } from '../../js/util/clock.js';

const S = (o) => JSON.stringify(o);
const K = 'KnowledgeIsPower.';
const tint = (r, g, b) => ({ r, g, b, a: 1 });

async function joined(opts) {
  const h = createHarness(opts);
  await h.start();
  return h;
}

// Lobby up to the confirmed profile. Returns the harness.
async function withProfile(h, { avatar = 'SPACEMAN', name = 'Ann' } = {}) {
  h.cmd(31);
  h.game.actions.pickAvatar(avatar);
  const req = h.take().find((m) => m.TypeString === K + 'ClientRequestAvatarMessage');
  h.kip('ServerAvatarRequestResponseMessage', { RequestID: req.RequestID, AvatarID: avatar, Available: true });
  h.game.actions.profilePhoto({ jpeg: jpeg(200) });
  h.game.actions.profileName(name);
  h.game.actions.profileConfirm();
  h.take();
  return h;
}

const players = [
  { SlotIndex: 0, Name: 'Bo', ImageGUID: 'g-bo', Colour: { r: 255, g: 255, b: 255, a: 255 }, Self: false, Away: false },
  { SlotIndex: 1, Name: 'Ann', ImageGUID: 'g-ann', Colour: { r: 255, g: 255, b: 255, a: 255 }, Self: true, Away: false },
  { SlotIndex: 2, Name: 'Cy', ImageGUID: '00000000-0000-0000-0000-000000000000', Colour: { r: 255, g: 255, b: 255, a: 255 }, Self: false, Away: true },
];

const trivia = (extra = {}) => ({
  QuestionID: 'TRV1', QuestionText: 'Which planet is red?', QuestionDuration: 15.0,
  Answers: [
    { DisplayIndex: 1, DisplayText: 'Venus', IsCorrect: false },
    { DisplayIndex: 0, DisplayText: 'Mars', IsCorrect: true },
    { DisplayIndex: 2, DisplayText: 'Pluto', IsCorrect: false },
    { DisplayIndex: 3, DisplayText: 'Moon', IsCorrect: false },
  ],
  PowerPlays: [{ PowerType: 5, Count: 1, Culprits: [0] }, { PowerType: 10, Count: 1, Culprits: [2] }],
  PowerPlayPlayers: players, RoundType: 1,
  BackgroundTint: tint(0.81, 0.51, 0.83), PrimaryTint: tint(1, 0.56, 0.62), SecondaryTint: tint(0.5, 0.5, 0.5),
  ...extra,
});

test('join echoes the interface version, then asks for a player id', async () => {
  const h = createHarness();
  await h.boot();
  await h.play();
  await h.join();
  assert.deepEqual(h.types(), ['InterfaceVersionMessage', 'ClientRequestPlayerIDMessage']);
  assert.equal(S(h.sent()[0]), '{"TypeString":"InterfaceVersionMessage","InterfaceVersion":"KIP_2016-11-14-1222"}');
  assert.equal(h.sent()[1].UID, h.game.uid);
});

test('a different interface version ends the session with the version popup', async () => {
  const h = createHarness();
  await h.boot();
  await h.play();
  await h.open();
  h.frame({ t: 'joined' });
  h.g2p({ TypeString: 'InterfaceVersionMessage', InterfaceVersion: '2016-07-12-1645' });
  assert.equal(h.at, 'connect');
  assert.equal(h.game.popup.reason, 'version');
});

test('EditProfile: device info, avatar list with availability from the status messages', async () => {
  const h = await joined();
  h.cmd(31);
  const sent = h.take();
  assert.deepEqual(sent.map((m) => m.TypeString), ['DeviceInfoMessage']);
  assert.equal(h.at, 'avatar');
  h.kip('ServerAvatarStatusMessage', { AvatarID: 'GOFF', Available: false });
  h.kip('ServerAvatarStatusMessage', { AvatarID: 'LOVER', Available: true });
  const v = h.view.data;
  assert.equal(v.avatars.length, 8);
  assert.deepEqual(v.avatars.map((a) => a.id), ['COWGIRL', 'GOFF', 'HOTDOGMAN', 'LOVER', 'MOUNTAINEER', 'SCIENTIST', 'SPACEMAN', 'MAGICIAN']);
  assert.equal(v.avatars.find((a) => a.id === 'GOFF').available, false);
  assert.equal(v.avatars.find((a) => a.id === 'LOVER').available, true);
  // a taken avatar cannot be requested
  h.game.actions.pickAvatar('GOFF');
  assert.deepEqual(h.take(), []);
});

test('profile: avatar request -> response -> confirm, selfie, name, then portrait and profile', async () => {
  const h = await joined();
  h.cmd(31);
  h.take();
  const a = h.game.actions;
  a.pickAvatar('SCIENTIST');
  const [req] = h.take();
  assert.equal(req.TypeString, K + 'ClientRequestAvatarMessage');
  assert.deepEqual(Object.keys(req), ['TypeString', 'RequestID', 'AvatarID', 'Request']);
  assert.equal(req.AvatarID, 'SCIENTIST');
  assert.equal(req.Request, true);
  assert.equal(h.view.data.pending, 'SCIENTIST');
  // a second pick while one is pending is ignored
  a.pickAvatar('COWGIRL');
  assert.deepEqual(h.take(), []);
  // a reply to another request is ignored
  h.kip('ServerAvatarRequestResponseMessage', { RequestID: 'other', AvatarID: 'SCIENTIST', Available: true });
  assert.equal(h.at, 'avatar');
  h.kip('ServerAvatarRequestResponseMessage', { RequestID: req.RequestID, AvatarID: 'SCIENTIST', Available: true });
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientConfirmAvatarMessage","AvatarID":"SCIENTIST"}']);
  assert.equal(h.at, 'selfie');
  assert.deepEqual(h.view.data, { avatarId: 'SCIENTIST', facing: 'user' });
  // the game reports our own avatar as taken: it stays ours
  h.kip('ServerAvatarStatusMessage', { AvatarID: 'SCIENTIST', Available: false });
  assert.equal(h.game.state.profile.avatarId, 'SCIENTIST');

  a.profilePhoto({ jpeg: jpeg(300) });
  assert.equal(h.at, 'name');
  a.profileName('   ');
  assert.equal(h.at, 'name');
  a.profileName('  Ann Example Long Name ');
  assert.equal(h.at, 'confirm');
  assert.equal(h.view.data.name, 'Ann Example ');
  a.profileEdit('name');
  a.profileName('Ann');
  assert.equal(h.at, 'confirm');
  assert.deepEqual({ ...h.view.data, portraitUrl: !!h.view.data.portraitUrl }, { name: 'Ann', avatarId: 'SCIENTIST', portraitUrl: true });
  a.profileConfirm();
  const sent = h.take();
  assert.equal(sent.length, 2);
  assert.equal(sent[0].TypeString, 'ClientImageResourceContentTransferMessage');
  assert.equal(sent[0].ImgType, 2);
  assert.match(sent[0].ImageGUID, /^[0-9a-f-]{36}$/);
  assert.equal(S(sent[1]), '{"TypeString":"ClientPlayerProfileMessage","playerName":"Ann","uppercasePlayerName":"ANN","deviceCultureName":"en-US","playerCardId":"CARD_1"}');
  const bins = h.tr().binaries();
  assert.equal(bins.length >= 1, true);
  assert.equal(h.at, 'holding:wait');
  assert.equal(h.backend.getItem('kip.name'), 'Ann');
  assert.equal(h.backend.getItem('kip.avatar'), 'SCIENTIST');
  assert.equal(h.backend.getItem('kip.portraitId'), sent[0].ImageGUID);
  assert.equal(h.backend.getItem('kip.profileDone'), '1');
});

test('profile: a refused avatar is marked taken; no reply frees the request', async () => {
  const h = await joined();
  h.cmd(31);
  h.take();
  h.game.actions.pickAvatar('GOFF');
  const [req] = h.take();
  h.kip('ServerAvatarRequestResponseMessage', { RequestID: req.RequestID, AvatarID: 'GOFF', Available: false });
  assert.equal(h.at, 'avatar');
  assert.equal(h.view.data.taken, 'GOFF');
  assert.equal(h.view.data.avatars.find((x) => x.id === 'GOFF').available, false);
  assert.deepEqual(h.take(), []);
  h.game.actions.pickAvatar('LOVER');
  h.take();
  assert.equal(h.view.data.pending, 'LOVER');
  await h.tick(TIMING.avatarReplyMs);
  assert.equal(h.view.data.pending, '');
});

test('profile: changing the avatar gives the old one back', async () => {
  const h = await withProfile(await joined(), { avatar: 'COWGIRL' });
  h.game.actions.profileEdit('avatar');
  h.game.actions.pickAvatar('GOFF');
  const [req] = h.take();
  h.kip('ServerAvatarRequestResponseMessage', { RequestID: req.RequestID, AvatarID: 'GOFF', Available: true });
  const sent = h.take();
  assert.deepEqual(sent.map((m) => [m.TypeString.replace(K, ''), m.AvatarID, m.Request]), [
    ['ClientConfirmAvatarMessage', 'GOFF', undefined],
    ['ClientRequestAvatarMessage', 'COWGIRL', false],
  ]);
  assert.equal(h.at, 'confirm', 'photo and name are kept');
});

test('a known player gets the saved avatar back and lands on confirm', async () => {
  const backend = createMemoryBackend();
  const h = await withProfile(await joined({ backend }), { avatar: 'MAGICIAN', name: 'Zed' });
  // a new session (the game restarted): the profile is offered again
  const h2 = createHarness({ backend });
  await h2.start({ sessionId: 99 });
  h2.cmd(31);
  const sent = h2.take();
  assert.deepEqual(sent.map((m) => m.TypeString), ['DeviceInfoMessage', K + 'ClientRequestAvatarMessage']);
  assert.equal(sent[1].AvatarID, 'MAGICIAN');
  h2.kip('ServerAvatarRequestResponseMessage', { RequestID: sent[1].RequestID, AvatarID: 'MAGICIAN', Available: true });
  assert.equal(h2.at, 'confirm');
  assert.equal(h2.view.data.name, 'Zed');
  assert.ok(h2.view.data.portraitUrl);
  assert.ok(h.game);
});

test('start prompt, hold to start, continue', async () => {
  const h = await withProfile(await joined());
  h.cmd(14);
  assert.equal(h.at, 'continue:start');
  h.game.actions.continuePressed();
  assert.deepEqual(h.take(), [], 'continue is not start');
  h.game.actions.startPressed();
  assert.deepEqual(h.take().map(S), ['{"TypeString":"StartGameButtonPressedResponseMessage","Response":9}']);
  assert.equal(h.at, 'holding:look-at-tv');
  h.cmd(4);
  assert.equal(h.at, 'continue:continue');
  h.game.actions.continuePressed();
  assert.deepEqual(h.take().map(S), ['{"TypeString":"ContinuePressedResponseMessage","Response":3}']);
  h.cmd(1);
  assert.equal(h.at, 'holding:wait');
});

test('holding screen types', async () => {
  const h = await joined();
  const seen = [];
  for (const type of [1, 4, 5, 6, 8, 9, 42]) {
    h.g2p(holdingMsg(type, type === 6 ? 'Hello' : ''));
    seen.push(h.at);
  }
  assert.deepEqual(seen, ['holding:blank', 'holding:look-at-tv', 'holding:wait', 'holding:custom', 'holding:rejoin', 'holding:get-ready', 'holding:look-at-tv']);
  h.g2p(holdingMsg(6, 'Hello'));
  assert.equal(h.view.data.text, 'Hello');
});

test('pause and unpause overlay', async () => {
  const h = await joined();
  h.cmd(29);
  assert.deepEqual(h.game.overlays.map((o) => o.id), ['pause']);
  h.cmd(30);
  assert.deepEqual(h.game.overlays, []);
});

test('theme from ServerColourMessage; all black keeps the previous one', () => {
  assert.equal(themeOf({ BackgroundTint: tint(0, 0, 0), PrimaryTint: tint(0, 0, 0), SecondaryTint: tint(0, 0, 0) }), null);
  assert.deepEqual(themeOf({ BackgroundTint: tint(0.75, 0.69, 0.59), PrimaryTint: tint(1, 0, 0), SecondaryTint: tint(0, 0, 1) }),
    { background: [191, 176, 150], primary: [255, 0, 0], secondary: [0, 0, 255] });
});

test('theme reaches game.state', async () => {
  const h = await joined();
  h.kip('ServerColourMessage', { BackgroundTint: tint(0.75, 0.69, 0.59), PrimaryTint: tint(1, 0, 0), SecondaryTint: tint(0, 0, 1), Rainbow: false, RoundType: -1 });
  assert.deepEqual(h.game.state.theme.background, [191, 176, 150]);
  h.kip('ServerColourMessage', { BackgroundTint: tint(0, 0, 0), PrimaryTint: tint(0, 0, 0), SecondaryTint: tint(0, 0, 0), Rainbow: false, RoundType: 4 });
  assert.deepEqual(h.game.state.theme.background, [191, 176, 150]);
  assert.equal(h.game.state.roundType, 4);
});

const choices = {
  CategoryChoices: [
    { DisplayText: 'Sports', Colour: tint(1, 0.784, 0.471), DoorIndex: 0, ChoiceType: 8 },
    { DisplayText: 'Films', Colour: tint(0.5, 0.5, 1), DoorIndex: 1, ChoiceType: 3 },
    { DisplayText: 'Lucky Dip', Colour: tint(0.2, 1, 0.2), DoorIndex: 2, ChoiceType: 7 },
    { DisplayText: 'The World Today', Colour: tint(1, 0.2, 0.2), DoorIndex: 6, ChoiceType: 5 },
  ],
  BackgroundTint: tint(0.81, 0.51, 0.83), PrimaryTint: tint(1, 0.56, 0.62), SecondaryTint: tint(0.5, 0.5, 0.5),
};

test('category select: shown at once, picking enabled by the request, index into the list', async () => {
  const h = await joined();
  h.kip('ServerCategorySelectChoices', choices);
  assert.equal(h.at, 'category:choose');
  assert.equal(h.view.data.canPick, false);
  assert.deepEqual(h.view.data.choices.map((c) => c.text), ['Sports', 'Films', 'Lucky Dip', 'The World Today']);
  assert.deepEqual(h.view.data.choices[0].colour, [255, 200, 120]);
  h.kip('ServerRequestCategorySelectChoice');
  assert.equal(h.view.data.canPick, true);
  assert.equal(h.view.data.duration, TIMING.categoryPickMs / 1000);
  h.game.actions.chooseCategory(3);
  h.game.actions.chooseCategory(1);
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientCategorySelectChoice","ChosenCategoryIndex":3}']);
  assert.equal(h.view.data.chosen, 3);
  assert.equal(h.view.data.canPick, false);
  await h.tick(TIMING.categoryPickMs + 10);
  assert.deepEqual(h.take(), [], 'no automatic pick after a choice');
});

test('category select: a door picked while the host still talks is sent with the request', async () => {
  const h = await joined();
  h.kip('ServerCategorySelectChoices', choices);
  h.game.actions.chooseCategory(3);
  assert.equal(h.view.data.chosen, 3);
  h.game.actions.chooseCategory(1);
  assert.equal(h.view.data.chosen, 1, 'can be changed until the game asks');
  assert.equal(h.view.data.sent, false);
  assert.deepEqual(h.take(), [], 'nothing goes out before the request');
  h.kip('ServerRequestCategorySelectChoice');
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientCategorySelectChoice","ChosenCategoryIndex":1}']);
  assert.equal(h.view.data.sent, true);
  h.game.actions.chooseCategory(2);
  await h.tick(TIMING.categoryPickMs + 10);
  assert.deepEqual(h.take(), [], 'one choice per request');
});

test('category select: the phone picks on its own when the time runs out', async () => {
  const h = await joined();
  h.kip('ServerCategorySelectChoices', choices);
  h.kip('ServerRequestCategorySelectChoice');
  await h.tick(TIMING.categoryPickMs - 1);
  assert.deepEqual(h.take(), []);
  await h.tick(1);
  const sent = h.take();
  assert.equal(sent.length, 1);
  assert.equal(sent[0].ChosenCategoryIndex, 0, 'random() is 0 in the harness');
});

test('power pick: override sent, stop answered with true, success shown', async () => {
  const h = await joined();
  h.kip('ServerCategorySelectChoices', choices);
  h.kip('ServerRequestCategorySelectChoice');
  h.game.actions.chooseCategory(0);
  h.take();
  h.kip('ServerBeginCategorySelectOverride', { DurationSeconds: 15.0, InitialCategorySelectChoice: 'The World Today', DoorIndex: 6 });
  assert.equal(h.at, 'category:override');
  assert.equal(h.view.data.initial, 'The World Today');
  assert.equal(h.view.data.overrideDuration, 15);
  assert.equal(h.view.data.result, '');
  await h.tick(3000);
  h.game.actions.powerPick();
  h.game.actions.powerPick();
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientCategorySelectOverride","DurationSeconds":3}']);
  assert.equal(h.view.data.result, 'attempting');
  assert.equal(h.game.state.overrideUsed, true);
  h.kip('ServerStopCategorySelectOverride');
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientStopCategorySelectOverrideResponse","OverrideSent":true}']);
  h.kip('ServerCategorySelectOverrideSuccess', { CategorySelectOverrideSuccess: true, CategorySelectOverridePlayerName: 'Ann' });
  assert.equal(h.view.data.result, 'accepted');
  h.g2p(holdingMsg(4));
  assert.equal(h.at, 'category:override', 'the result stays until the next step');
  // next round: Power Pick is used up
  h.kip('ServerCategorySelectChoices', choices);
  h.kip('ServerBeginCategorySelectOverride', { DurationSeconds: 15.0, InitialCategorySelectChoice: 'Films', DoorIndex: 1 });
  assert.equal(h.view.data.result, 'closed');
  h.game.actions.powerPick();
  assert.deepEqual(h.take(), []);
});

test('power pick: no override, the window closes, stop answered with false', async () => {
  const h = await joined();
  h.kip('ServerCategorySelectChoices', choices);
  h.kip('ServerBeginCategorySelectOverride', { DurationSeconds: 11.0, InitialCategorySelectChoice: 'Films', DoorIndex: 1 });
  await h.tick(11000);
  assert.equal(h.view.data.result, 'closed');
  h.game.actions.powerPick();
  assert.deepEqual(h.take(), []);
  h.kip('ServerStopCategorySelectOverride');
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientStopCategorySelectOverrideResponse","OverrideSent":false}']);
  assert.equal(h.at, 'holding:look-at-tv');
});

test('power pick: beaten by another player', async () => {
  const h = await joined();
  h.kip('ServerCategorySelectChoices', choices);
  h.kip('ServerBeginCategorySelectOverride', { DurationSeconds: 15.0, InitialCategorySelectChoice: 'Films', DoorIndex: 1 });
  h.game.actions.powerPick();
  h.kip('ServerCategorySelectOverrideSuccess', { CategorySelectOverrideSuccess: false, CategorySelectOverridePlayerName: 'Bo' });
  assert.equal(h.view.data.result, 'rejected');
  assert.equal(h.view.data.by, 'Bo');
});

const powerPhase = {
  PowerPlays: [
    { DisplayIndex: 0, PowerType: 4, PowerTarget: 2, PowerPlayTargets: [0, 2], New: false, TargetCount: 1 },
    { DisplayIndex: 1, PowerType: 8, PowerTarget: 4, PowerPlayTargets: [0, 1, 2], New: true, TargetCount: 3 },
    { DisplayIndex: 2, PowerType: -1, PowerTarget: -1, PowerPlayTargets: [], New: false, TargetCount: -1 },
  ],
  PowerPlayPlayers: players, RoundType: 1,
};

test('power plays: empty slots hidden, targets picked, exact reply', async () => {
  const h = await joined();
  h.kip('ServerBeginPowerPlayPhase', powerPhase);
  assert.equal(h.at, 'powerplay');
  const d = h.view.data;
  assert.deepEqual(d.slots.map((s) => [s.index, s.type, s.isNew]), [[0, 4, false], [1, 8, true]]);
  assert.deepEqual(d.players.map((p) => [p.slot, p.name, p.imageGuid, p.self, p.away]),
    [[0, 'Bo', 'g-bo', false, false], [1, 'Ann', 'g-ann', true, false], [2, 'Cy', '', false, true]]);
  assert.equal(d.canPick, false);
  assert.equal(h.game.actions.choosePowerPlay(0, [2]), false, 'not before the request');
  h.kip('ServerRequestPowerPlayChoice');
  assert.equal(h.view.data.canPick, true);
  assert.equal(h.game.actions.choosePowerPlay(0, [1]), false, 'own slot is not a target');
  assert.equal(h.game.actions.choosePowerPlay(0, [0, 2]), false, 'one target only');
  assert.equal(h.game.actions.choosePowerPlay(0, [2]), true);
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientPowerPlayChoice","PowerPlaySlotIndex":0,"TargetSlotIndex":[2]}']);
  assert.equal(h.at, 'holding:wait');
  await h.tick(TIMING.powerPlayPickMs);
  assert.deepEqual(h.take(), []);
});

test('power plays: fixed targets are sent as given; timeout picks the first slot', async () => {
  const h = await joined();
  h.kip('ServerBeginPowerPlayPhase', powerPhase);
  h.kip('ServerRequestPowerPlayChoice');
  h.game.actions.choosePowerPlay(1);
  assert.deepEqual(h.take()[0].TargetSlotIndex, [0, 1, 2]);

  const h2 = await joined();
  h2.kip('ServerBeginPowerPlayPhase', powerPhase);
  h2.kip('ServerRequestPowerPlayChoice');
  await h2.tick(TIMING.powerPlayPickMs);
  assert.deepEqual(h2.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientPowerPlayChoice","PowerPlaySlotIndex":0,"TargetSlotIndex":[0]}']);
});

test('power play helpers', () => {
  assert.equal(targetIsChosen(2), true);
  assert.equal(targetIsChosen(4), false);
  assert.equal(defaultPowerPlay([]), null);
  assert.deepEqual(defaultPowerPlay(powerSlotsOf({ PowerPlays: [{ DisplayIndex: 0, PowerType: 7, PowerTarget: 7, PowerPlayTargets: [0, 1, 2], TargetCount: 2 }] })),
    { slot: 0, targets: [0, 1] });
});

test('trivia: answers in display order, effects with culprits, answer time and stats', async () => {
  const h = await joined();
  h.kip('ServerBeginTriviaAnsweringPhase', trivia());
  assert.equal(h.at, 'trivia');
  const d = h.view.data;
  assert.deepEqual(d.answers, [{ index: 0, text: 'Mars' }, { index: 1, text: 'Venus' }, { index: 2, text: 'Pluto' }, { index: 3, text: 'Moon' }]);
  assert.equal('correct' in d.answers[0], false, 'the correct answer is not revealed');
  assert.equal(d.duration, 15);
  assert.equal(d.startedAt, START);
  assert.deepEqual(d.effects.map((e) => [e.type, e.parts, e.culprits.map((c) => c.name)]), [[5, ['bombs'], ['Bo']], [10, ['gloop', 'ice'], ['Cy']]]);
  assert.deepEqual(h.game.state.theme.primary, [255, 143, 158]);
  await h.tick(2000);
  h.game.actions.triviaProgress({ bombs: 1, paintTotal: 2, paint: [2, 1, 0, 0], iceTotal: 3, ice: [3, 0, 0, 0] });
  h.game.actions.triviaAnswer(9);
  assert.deepEqual(h.take(), [], 'unknown answer index');
  h.game.actions.triviaAnswer(0);
  h.game.actions.triviaAnswer(1);
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientTriviaAnswer","ChosenAnswerDisplayIndex":0,"AnswerTime":2,"NumBombsExploded":1,"PaintCleared":true,"IceCleared":true,"NumWrongAnswers":0,'
    + '"TotalPaintLayersPerAnswer":2,"PaintLayersClearedAnswer0":2,"PaintLayersClearedAnswer1":1,"PaintLayersClearedAnswer2":0,"PaintLayersClearedAnswer3":0,'
    + '"TotalIceLayersPerAnswer":3,"IceLayersClearedAnswer0":3,"IceLayersClearedAnswer1":0,"IceLayersClearedAnswer2":0,"IceLayersClearedAnswer3":0}']);
  assert.equal(h.at, 'holding:sent');
  await h.tick(20000);
  assert.deepEqual(h.take(), [], 'no timeout after an answer');
});

test('trivia: the phone times out with -1 and the full duration', async () => {
  const h = await joined();
  h.kip('ServerBeginTriviaAnsweringPhase', trivia({ PowerPlays: [] }));
  h.game.actions.triviaProgress({ bombs: 2 });
  await h.tick(14999);
  assert.deepEqual(h.take(), []);
  await h.tick(1);
  const [m] = h.take();
  assert.equal(m.ChosenAnswerDisplayIndex, -1);
  assert.equal(m.AnswerTime, 15);
  assert.equal(m.NumBombsExploded, 2);
  assert.equal(m.PaintCleared, false);
  assert.equal(h.at, 'holding:look-at-tv');
  h.game.actions.triviaAnswer(0);
  assert.deepEqual(h.take(), []);
});

test('trivia: GET_READY during the phase is ignored, LOOK_AT_TV submits what there is', async () => {
  const h = await joined();
  h.kip('ServerBeginTriviaAnsweringPhase', trivia());
  h.g2p(holdingMsg(9));
  assert.equal(h.at, 'trivia');
  h.g2p(holdingMsg(4));
  assert.equal(h.take()[0].ChosenAnswerDisplayIndex, -1);
  assert.equal(h.at, 'holding:look-at-tv');
});

test('final round: the view carries the correct answers for the retry rule, wrong taps are reported', async () => {
  const h = await joined();
  h.kip('ServerBeginTriviaAnsweringPhase', trivia({ RoundType: 5 }));
  assert.equal(h.at, 'trivia:final');
  assert.equal(h.view.data.answers.find((a) => a.index === 0).correct, true);
  h.game.actions.triviaAnswer(0, { wrong: 2 });
  assert.equal(h.take()[0].NumWrongAnswers, 2);
});

const linking = {
  QuestionID: 'LSL1', QuestionText: 'Link the numbers', QuestionDuration: 35.0,
  LinkingAnswers: [
    { DisplayText: 'One', AnswerID: 'A01', MatchIndex: 3, Direction: 1 },
    { DisplayText: 'Two', AnswerID: 'A02', MatchIndex: 2, Direction: 1 },
    { DisplayText: '2', AnswerID: 'B02', MatchIndex: 1, Direction: 2 },
    { DisplayText: '1', AnswerID: 'B01', MatchIndex: 0, Direction: 2 },
  ],
};

test('linking: per link an intermediate answer, all linked submits', async () => {
  const h = await joined();
  h.kip('ServerBeginLinkingAnsweringPhase', linking);
  assert.equal(h.at, 'linking');
  assert.deepEqual(h.view.data.items.map((i) => i.side), ['a', 'a', 'b', 'b']);
  assert.equal(h.view.data.question, 'Link the numbers');
  const a = h.game.actions;
  assert.equal(a.link(0, 1), false, 'same side');
  assert.equal(a.link(2, 0), false, 'wrong pair, sides in any order');
  assert.equal(a.link(0, 3), false, 'already linked');
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientChallengeIntermediateAnswer","Correct":false}']);
  a.link(1, 3);
  assert.deepEqual(h.take().map(S), [
    '{"TypeString":"KnowledgeIsPower.ClientChallengeIntermediateAnswer","Correct":false}',
    '{"TypeString":"KnowledgeIsPower.ClientLinkingAnswer","ClientLinkingCorrectAnswerCount":0,"ClientAnswers":[{"FromID":"A01","ToID":"B02","Correct":false},{"FromID":"A02","ToID":"B01","Correct":false}]}',
  ]);
  assert.equal(h.at, 'holding:sent');
});

test('linking: timeout submits the links made so far', async () => {
  const h = await joined();
  h.kip('ServerBeginLinkingAnsweringPhase', linking);
  h.game.actions.link(0, 3);
  h.take();
  await h.live(35000);
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientLinkingAnswer","ClientLinkingCorrectAnswerCount":1,"ClientAnswers":[{"FromID":"A01","ToID":"B01","Correct":true}]}']);
  assert.equal(h.at, 'holding:look-at-tv');
});

const sorting = {
  QuestionID: 'SRT1', QuestionText: 'Cat or dog?', LeftBucketLabel: 'Cat', LeftBucketID: 'G1', RightBucketLabel: 'Dog', RightBucketID: 'G2', QuestionDuration: 35.0,
  SortingAnswers: [
    { DisplayText: 'Meow', AnswerID: 'S1', AnswerDirection: 1 },
    { DisplayText: 'Woof', AnswerID: 'S2', AnswerDirection: 2 },
  ],
};

test('sorting: each item sorted once, all sorted submits', async () => {
  const h = await joined();
  h.kip('ServerBeginSortingAnsweringPhase', sorting);
  assert.equal(h.at, 'sorting');
  assert.deepEqual(h.view.data.left, { label: 'Cat' });
  const a = h.game.actions;
  assert.equal(a.sortItem(0, 'left'), true);
  assert.equal(a.sortItem(0, 'right'), false);
  assert.equal(a.sortItem(1, 'up'), false);
  a.sortItem(1, 'left');
  assert.deepEqual(h.take().map(S), [
    '{"TypeString":"KnowledgeIsPower.ClientChallengeIntermediateAnswer","Correct":true}',
    '{"TypeString":"KnowledgeIsPower.ClientChallengeIntermediateAnswer","Correct":false}',
    '{"TypeString":"KnowledgeIsPower.ClientSortingAnswer","ClientSortingCorrectAnswerCount":1,"SortingAnswers":[{"AnswerID":"S1","AnswerBucketID":"G1","Correct":true},{"AnswerID":"S2","AnswerBucketID":"G1","Correct":false}]}',
  ]);
});

test('sorting: timeout submits the sorted items', async () => {
  const h = await joined();
  h.kip('ServerBeginSortingAnsweringPhase', sorting);
  await h.live(35000);
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientSortingAnswer","ClientSortingCorrectAnswerCount":0,"SortingAnswers":[]}']);
});

const guess = {
  QuestionID: 'GSS1', QuestionText: 'How long?', QuestionDuration: 20.0, MinimumValue: 5, MaximumValue: 30, CorrectValue: 12,
  Interval: 1, Unit: 'centimetres', GUQData: '', ResourceMap: [],
};

test('guesstimate: slider value snapped, submitted once; the request submits too', async () => {
  const h = await joined();
  h.kip('ServerBeginGuesstimateAnsweringPhase', guess);
  assert.equal(h.at, 'guesstimate');
  assert.equal(h.view.data.value, 18);
  assert.equal(h.view.data.unit, 'centimetres');
  h.game.actions.guessChanged(27.4);
  h.game.actions.guessSubmit();
  h.game.actions.guessSubmit(10);
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientGuesstimateAnswer","ClientGuesstimateAnswerValue":27}']);

  h.kip('ServerBeginGuesstimateAnsweringPhase', guess);
  h.game.actions.guessChanged(99);
  h.kip('ServerRequestGuesstimateAnswer');
  assert.equal(h.take()[0].ClientGuesstimateAnswerValue, 30);
});

test('end of game, facts and the fact count', async () => {
  const h = await joined();
  h.kip('ServerRequestEndOfGameFactCount');
  assert.deepEqual(h.take().map(S), ['{"TypeString":"KnowledgeIsPower.ClientEndOfGameFactCount","FactCount":70}']);
  h.cmd(15);
  assert.equal(h.at, 'endgame:end');
  h.g2p({ TypeString: 'ClientEndOfGameFactCommandMessage', action: 32, time: 0, FactNumber: 7 });
  assert.equal(h.at, 'endgame:fact');
  assert.deepEqual(h.view.data, { factNumber: 7 });
});

test('rejoin: REJOIN holding, then the own profile is restored with the saved portrait', async () => {
  const backend = createMemoryBackend();
  const h = await withProfile(await joined({ backend }), { avatar: 'GOFF', name: 'Ann' });
  const guid = backend.getItem('kip.portraitId');
  const uid = h.game.uid;
  // the page reloads: same uid, same session
  const h2 = createHarness({ backend });
  await h2.start();
  assert.equal(h2.game.uid, uid);
  assert.equal(h2.game.state.profile.name, 'Ann');
  assert.ok(h2.game.state.profile.portraitUrl);
  h2.g2p(holdingMsg(8));
  assert.equal(h2.at, 'holding:rejoin');
  h2.g2p({ TypeString: 'RejoiningClientOwnProfileMessage', Name: 'Ann', PortraitGUID: guid, Colour: { r: 255, g: 255, b: 255, a: 255 }, AvatarID: 'GOFF' });
  assert.equal(h2.game.state.profile.avatarId, 'GOFF');
  assert.equal(h2.game.state.profile.portraitGuid, guid);
  assert.ok(h2.game.resources.has(guid));
  await flush();
});

test('an answer phase survives a reconnect: the timeout answer goes to the new link', async () => {
  const h = await joined();
  h.kip('ServerBeginTriviaAnsweringPhase', trivia());
  h.tr().remoteClose();
  await h.tick(0);
  assert.equal(h.factory.created.length, 2);
  await h.join();
  h.take();
  await h.live(15000);
  assert.deepEqual(h.take().map((m) => [m.TypeString, m.ChosenAnswerDisplayIndex]), [[K + 'ClientTriviaAnswer', -1]]);
});

test('leaving ends the phase and its timer', async () => {
  const h = await joined();
  h.kip('ServerBeginTriviaAnsweringPhase', trivia());
  await h.game.actions.leave();
  await h.tick(20000);
  assert.deepEqual(h.factory.created.flatMap((t) => t.msgs()).filter((m) => m.TypeString === K + 'ClientTriviaAnswer'), []);
});
