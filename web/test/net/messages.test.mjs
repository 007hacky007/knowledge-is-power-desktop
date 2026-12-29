import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import path from 'node:path';

import {
  build, checkGameMessage, isValidGameMessage, PHONE_TO_GAME, GAME_TO_PHONE, INTERFACE_VERSION, KIP, shortType,
} from '../../js/net/messages.js';

const S = (o) => JSON.stringify(o);

function samples() {
  return {
    InterfaceVersionMessage: build.interfaceVersion(),
    ClientRequestPlayerIDMessage: build.clientRequestPlayerId('u'),
    DeviceInfoMessage: build.deviceInfo({ DeviceSize: 1, DeviceOS: 5, DeviceModel: 'Desktop', DeviceType: 'Desktop', DeviceUID: 'u', DeviceOperatingSystem: 'Web' }),
    ClientPlayerProfileMessage: build.clientPlayerProfile({ name: 'a', locale: 'en', cardId: 'CARD_1' }),
    ClientDisconnectMessage: build.clientDisconnect(),
    ContinuePressedResponseMessage: build.continuePressed(),
    StartGameButtonPressedResponseMessage: build.startGameButtonPressed(),
    ClientImageResourceContentTransferMessage: build.imageTransfer(1, 'g', 2),
    RequestResourceMessage: build.requestResource('g'),
    AllResourcesReceivedMessage: build.allResourcesReceived([]),
    ClientRequestAvatarMessage: build.requestAvatar('r', 'GOFF'),
    ClientConfirmAvatarMessage: build.confirmAvatar('GOFF'),
    ClientCategorySelectChoice: build.categoryChoice(1),
    ClientCategorySelectOverride: build.categoryOverride(3),
    ClientStopCategorySelectOverrideResponse: build.stopOverrideResponse(true),
    ClientEndOfGameFactCount: build.endOfGameFactCount(70),
    ClientPowerPlayChoice: build.powerPlayChoice(0, [1]),
    ClientTriviaAnswer: build.triviaAnswer({ index: 0, time: 1 }),
    ClientGuesstimateAnswer: build.guesstimateAnswer(3),
    ClientChallengeIntermediateAnswer: build.intermediateAnswer(true),
    ClientLinkingAnswer: build.linkingAnswer([]),
    ClientSortingAnswer: build.sortingAnswer([]),
  };
}

test('phone -> game builders produce exact JSON', () => {
  const rows = [
    [build.interfaceVersion(), '{"TypeString":"InterfaceVersionMessage","InterfaceVersion":"KIP_2016-11-14-1222"}'],
    [build.clientPlayerProfile({ name: 'Bot0', locale: 'en-GB', cardId: 'CARD_1' }),
      '{"TypeString":"ClientPlayerProfileMessage","playerName":"Bot0","uppercasePlayerName":"BOT0","deviceCultureName":"en-GB","playerCardId":"CARD_1"}'],
    [build.startGameButtonPressed(), '{"TypeString":"StartGameButtonPressedResponseMessage","Response":9}'],
    [build.continuePressed(), '{"TypeString":"ContinuePressedResponseMessage","Response":3}'],
    [build.imageTransfer(100, 'abc', 2), '{"TypeString":"ClientImageResourceContentTransferMessage","TransferID":100,"ImageGUID":"abc","ImgType":2}'],
    [build.requestAvatar('r1', 'SPACEMAN'), '{"TypeString":"KnowledgeIsPower.ClientRequestAvatarMessage","RequestID":"r1","AvatarID":"SPACEMAN","Request":true}'],
    [build.categoryChoice(3), '{"TypeString":"KnowledgeIsPower.ClientCategorySelectChoice","ChosenCategoryIndex":3}'],
    [build.categoryOverride(3), '{"TypeString":"KnowledgeIsPower.ClientCategorySelectOverride","DurationSeconds":3}'],
    [build.powerPlayChoice(0, [1]), '{"TypeString":"KnowledgeIsPower.ClientPowerPlayChoice","PowerPlaySlotIndex":0,"TargetSlotIndex":[1]}'],
    [build.guesstimateAnswer(28), '{"TypeString":"KnowledgeIsPower.ClientGuesstimateAnswer","ClientGuesstimateAnswerValue":28}'],
    [build.linkingAnswer([{ from: 'A', to: 'B', correct: true }, { from: 'C', to: 'D', correct: false }]),
      '{"TypeString":"KnowledgeIsPower.ClientLinkingAnswer","ClientLinkingCorrectAnswerCount":1,"ClientAnswers":[{"FromID":"A","ToID":"B","Correct":true},{"FromID":"C","ToID":"D","Correct":false}]}'],
    [build.sortingAnswer([{ id: 'S1', bucket: 'G1', correct: true }]),
      '{"TypeString":"KnowledgeIsPower.ClientSortingAnswer","ClientSortingCorrectAnswerCount":1,"SortingAnswers":[{"AnswerID":"S1","AnswerBucketID":"G1","Correct":true}]}'],
  ];
  for (const [o, want] of rows) assert.equal(S(o), want);
  assert.equal(INTERFACE_VERSION, 'KIP_2016-11-14-1222');
});

test('profile: never an empty field', () => {
  const m = build.clientPlayerProfile({ name: 'straße', locale: '' });
  assert.equal(m.uppercasePlayerName, 'STRASSE');
  assert.ok(m.deviceCultureName && m.playerCardId);
  assert.equal(build.clientPlayerProfile({ name: 'i', locale: 'tr-TR' }).uppercasePlayerName, 'İ');
});

test('trivia answer: every stat field in order, missing stats are 0', () => {
  const m = build.triviaAnswer({ index: -1, time: 15 });
  assert.deepEqual(Object.keys(m), ['TypeString', 'ChosenAnswerDisplayIndex', 'AnswerTime', 'NumBombsExploded', 'PaintCleared', 'IceCleared',
    'NumWrongAnswers', 'TotalPaintLayersPerAnswer', 'PaintLayersClearedAnswer0', 'PaintLayersClearedAnswer1', 'PaintLayersClearedAnswer2',
    'PaintLayersClearedAnswer3', 'TotalIceLayersPerAnswer', 'IceLayersClearedAnswer0', 'IceLayersClearedAnswer1', 'IceLayersClearedAnswer2',
    'IceLayersClearedAnswer3']);
  assert.equal(m.ChosenAnswerDisplayIndex, -1);
  assert.equal(m.AnswerTime, 15);
  assert.equal(m.PaintCleared, false);
});

test('PHONE_TO_GAME lists every builder', () => {
  const types = Object.values(samples()).map((m) => m.TypeString).sort();
  assert.deepEqual([...PHONE_TO_GAME].sort(), types);
});

test('generic shape rules', () => {
  assert.equal(checkGameMessage(null), 'not an object');
  assert.equal(checkGameMessage([]), 'not an object');
  assert.equal(checkGameMessage({}), 'no TypeString');
  assert.match(checkGameMessage({ TypeString: 'AnswerIndexResponseMessage' }), /unknown type/);
  assert.equal(shortType(KIP + 'ServerColourMessage'), 'ServerColourMessage');
});

test('game -> phone validators', () => {
  const ok = [
    { TypeString: 'InterfaceVersionMessage', InterfaceVersion: 'KIP_2016-11-14-1222' },
    { TypeString: 'SessionStateMessage', SessionID: 4 },
    { TypeString: 'AssignPlayerIDAndSlotMessage', PlayerID: 0, SlotID: 0, UDPPortOffset: 0, DisplayName: 'Player 1', PSNID: '' },
    { TypeString: 'ClientQuizCommandMessage', action: 31, time: 0 },
    { TypeString: 'ClientHoldingScreenCommandMessage', action: 5, time: 0, HoldingScreenText: '', HoldingScreenType: 9, OtherPlayerIndex: -1, ShowPortraitPhotoControls: false },
    { TypeString: 'ClientEndOfGameFactCommandMessage', action: 32, time: 0, FactNumber: 3 },
    { TypeString: 'RejoiningClientOwnProfileMessage', Name: 'Bot2', PortraitGUID: 'g', Colour: { r: 255, g: 255, b: 255, a: 255 }, AvatarID: 'SPACEMAN' },
    { TypeString: KIP + 'ServerAvatarStatusMessage', AvatarID: 'GOFF', Available: false },
    { TypeString: KIP + 'ServerAvatarRequestResponseMessage', RequestID: 'r', AvatarID: 'GOFF', Available: true },
    { TypeString: KIP + 'ServerCategorySelectChoices', CategoryChoices: [] },
    { TypeString: KIP + 'ServerBeginCategorySelectOverride', DurationSeconds: 15.0, InitialCategorySelectChoice: 'x', DoorIndex: 6 },
    { TypeString: KIP + 'ServerBeginPowerPlayPhase', PowerPlays: [], PowerPlayPlayers: [], RoundType: 1 },
    { TypeString: KIP + 'ServerBeginTriviaAnsweringPhase', QuestionDuration: 15.0, Answers: [], PowerPlays: [] },
    { TypeString: KIP + 'ServerBeginLinkingAnsweringPhase', QuestionDuration: 35.0, LinkingAnswers: [] },
    { TypeString: KIP + 'ServerBeginSortingAnsweringPhase', QuestionDuration: 35.0, SortingAnswers: [], LeftBucketID: 'a', RightBucketID: 'b' },
    { TypeString: KIP + 'ServerBeginGuesstimateAnsweringPhase', QuestionDuration: 20, MinimumValue: 5, MaximumValue: 30 },
  ];
  for (const m of ok) assert.equal(checkGameMessage(m), null, m.TypeString);
  const bad = [
    { TypeString: 'InterfaceVersionMessage', InterfaceVersion: null },
    { TypeString: 'SessionStateMessage', SessionID: 0 },
    { TypeString: 'ClientQuizCommandMessage', action: -1 },
    { TypeString: 'ClientHoldingScreenCommandMessage', action: 4, HoldingScreenType: 4 },
    { TypeString: 'ClientHoldingScreenCommandMessage', action: 5, HoldingScreenType: 0 },
    { TypeString: 'ClientEndOfGameFactCommandMessage', action: 32 },
    { TypeString: 'RejoiningClientOwnProfileMessage', Name: '' },
    { TypeString: KIP + 'ServerAvatarStatusMessage', AvatarID: '' },
    { TypeString: KIP + 'ServerBeginTriviaAnsweringPhase', QuestionDuration: 0, Answers: [] },
    { TypeString: KIP + 'ServerBeginTriviaAnsweringPhase', QuestionDuration: 15 },
    { TypeString: KIP + 'ServerBeginGuesstimateAnsweringPhase', QuestionDuration: 20, MinimumValue: 5, MaximumValue: 5 },
  ];
  for (const m of bad) assert.equal(isValidGameMessage(m), false, S(m));
});

// Cross-check against the extracted message classes (work/messages.json, not committed).
const here = path.dirname(fileURLToPath(import.meta.url));
const catalogue = path.resolve(here, '../../../work/messages.json');

test('builders have the fields of the app classes', { skip: !existsSync(catalogue) && 'work/messages.json not present' }, () => {
  const cat = JSON.parse(readFileSync(catalogue, 'utf8'));
  for (const [name, obj] of Object.entries(samples())) {
    const fields = cat.app[name];
    assert.ok(fields, 'app knows ' + name);
    const want = fields.map((f) => f.split(':')[0]);
    const got = Object.keys(obj).filter((n) => n !== 'TypeString');
    assert.deepEqual(got, want, name);
  }
  for (const name of GAME_TO_PHONE) {
    const short = shortType(name);
    if (short === 'ClientHoldingScreenCommandMessage' || short === 'ClientEndOfGameFactCommandMessage') continue; // command subclasses
    assert.ok(cat.game[short] || cat.app[short], 'catalogue lists ' + name);
  }
});
