// Knowledge is Power message catalogue: builders for every phone -> game
// message the page sends (exact field order of work/messages.json, app side)
// and validators for every game -> phone message the page handles.
// Message flow: docs/notes/phone-flow.md.

export const INTERFACE_VERSION = 'KIP_2016-11-14-1222';

// Classes in the KnowledgeIsPower namespace carry the prefix in TypeString.
export const KIP = 'KnowledgeIsPower.';

export const ACTION = Object.freeze({
  NotSet: -1, Idle: 1, ContinueButton: 4, HoldingScreen: 5, StartGameButtonPrompt: 14,
  EndOfGameMessage: 15, Pause: 29, Unpause: 30, EditProfile: 31, EndOfGameFact: 32,
});

export const HOLDING = Object.freeze({
  NONE: 0, BLANK: 1, LOOK_AT_TV: 4, WAITING_FOR_NEW_JOINERS: 5, CUSTOM_MESSAGE: 6, REJOIN: 8, GET_READY: 9,
});

export const ROUND = Object.freeze({
  None: -1, Trivia: 1, Guesstimate: 2, Sorting: 3, Linking: 4, FinalRound: 5,
});

export const POWER = Object.freeze({
  Empty: -1, Bet: 1, Duel: 2, Buddyup: 3, Freeze: 4, Bomb: 5, Overload: 6, Paint: 7, Flashpoints: 8,
  Mask: 9, GloopFreeze: 10, FreezeBomb: 11, GloopNibblers: 12,
});

export const TARGET = Object.freeze({
  None: -1, Self: 1, Others: 2, Any: 3, All: 4, AllOthers: 5, AnyOthers: 6, MultipleOthers: 7,
});

export const AVATARS = Object.freeze([
  'COWGIRL', 'GOFF', 'HOTDOGMAN', 'LOVER', 'MOUNTAINEER', 'SCIENTIST', 'SPACEMAN', 'MAGICIAN',
]);

export const DISCONNECT = Object.freeze({
  Default: 0, GameFull: 2, ConnectionFailed: 3, ConnectionRejected: 4, VersionDisparity: 5,
  OnlyOnePlayer: 6, ConnectionNotAllowed: 7,
});

export const IMG = Object.freeze({ Unspecified: 0, PlayerPortrait: 2 });

export const REQUIREMENT = Object.freeze({ NoRequirement: 0, Required: 1, SafeToUnload: 2 });

export const RESPONSE = Object.freeze({
  NotSet: 0, ContinuePressed: 3, StartButtonPressed: 9, DeviceInfo: 10,
});

// Number of end-of-game facts the app knows (KFC00001..KFC00070).
export const FACT_COUNT = 70;

// ---------------------------------------------------------------- builders

const int = (v) => Math.trunc(Number(v)) || 0;
const num = (v) => (Number.isFinite(Number(v)) ? Number(v) : 0);
const str = (v) => (v === undefined || v === null ? '' : String(v));
const bool = (v) => !!v;

function upperName(n, locale) {
  try {
    return n.toLocaleUpperCase(locale || undefined);
  } catch {
    return n.toUpperCase();
  }
}

export const build = {
  interfaceVersion: () => ({ TypeString: 'InterfaceVersionMessage', InterfaceVersion: INTERFACE_VERSION }),

  clientRequestPlayerId: (uid) => ({ TypeString: 'ClientRequestPlayerIDMessage', UID: str(uid) }),

  deviceInfo: (d) => ({
    TypeString: 'DeviceInfoMessage',
    Response: RESPONSE.DeviceInfo,
    DeviceSize: int(d.DeviceSize),
    DeviceOS: int(d.DeviceOS),
    DeviceModel: str(d.DeviceModel),
    DeviceType: str(d.DeviceType),
    DeviceUID: str(d.DeviceUID),
    DeviceOperatingSystem: str(d.DeviceOperatingSystem),
  }),

  // All four strings must be non-empty or the game drops the message.
  clientPlayerProfile: ({ name, locale, cardId }) => {
    const n = str(name);
    return {
      TypeString: 'ClientPlayerProfileMessage',
      playerName: n,
      uppercasePlayerName: upperName(n, locale),
      deviceCultureName: str(locale) || 'en-GB',
      playerCardId: str(cardId) || 'CARD_1',
    };
  },

  clientDisconnect: () => ({ TypeString: 'ClientDisconnectMessage' }),

  continuePressed: () => ({ TypeString: 'ContinuePressedResponseMessage', Response: RESPONSE.ContinuePressed }),

  startGameButtonPressed: () => ({
    TypeString: 'StartGameButtonPressedResponseMessage', Response: RESPONSE.StartButtonPressed,
  }),

  imageTransfer: (transferId, guid, imgType) => ({
    TypeString: 'ClientImageResourceContentTransferMessage',
    TransferID: int(transferId),
    ImageGUID: str(guid),
    ImgType: int(imgType),
  }),

  requestResource: (guid) => ({ TypeString: 'RequestResourceMessage', ResourceGUID: str(guid) }),

  allResourcesReceived: (requirements) => ({
    TypeString: 'AllResourcesReceivedMessage',
    Requirements: requirements.map((r) => ({ GUID: str(r.GUID), Rqrmnt: int(r.Rqrmnt) })),
  }),

  requestAvatar: (requestId, avatarId, request = true) => ({
    TypeString: KIP + 'ClientRequestAvatarMessage', RequestID: str(requestId), AvatarID: str(avatarId), Request: bool(request),
  }),

  confirmAvatar: (avatarId) => ({ TypeString: KIP + 'ClientConfirmAvatarMessage', AvatarID: str(avatarId) }),

  categoryChoice: (index) => ({ TypeString: KIP + 'ClientCategorySelectChoice', ChosenCategoryIndex: int(index) }),

  categoryOverride: (seconds) => ({ TypeString: KIP + 'ClientCategorySelectOverride', DurationSeconds: num(seconds) }),

  stopOverrideResponse: (sent) => ({ TypeString: KIP + 'ClientStopCategorySelectOverrideResponse', OverrideSent: bool(sent) }),

  endOfGameFactCount: (count) => ({ TypeString: KIP + 'ClientEndOfGameFactCount', FactCount: int(count) }),

  powerPlayChoice: (slotIndex, targets) => ({
    TypeString: KIP + 'ClientPowerPlayChoice',
    PowerPlaySlotIndex: int(slotIndex),
    TargetSlotIndex: (Array.isArray(targets) ? targets : []).map(int),
  }),

  // s: { index, time, bombs, paintCleared, iceCleared, wrong, paintTotal, paint[4], iceTotal, ice[4] }
  triviaAnswer: (s) => {
    const p = Array.isArray(s.paint) ? s.paint : [];
    const c = Array.isArray(s.ice) ? s.ice : [];
    return {
      TypeString: KIP + 'ClientTriviaAnswer',
      ChosenAnswerDisplayIndex: int(s.index),
      AnswerTime: num(s.time),
      NumBombsExploded: int(s.bombs),
      PaintCleared: bool(s.paintCleared),
      IceCleared: bool(s.iceCleared),
      NumWrongAnswers: int(s.wrong),
      TotalPaintLayersPerAnswer: int(s.paintTotal),
      PaintLayersClearedAnswer0: int(p[0]),
      PaintLayersClearedAnswer1: int(p[1]),
      PaintLayersClearedAnswer2: int(p[2]),
      PaintLayersClearedAnswer3: int(p[3]),
      TotalIceLayersPerAnswer: int(s.iceTotal),
      IceLayersClearedAnswer0: int(c[0]),
      IceLayersClearedAnswer1: int(c[1]),
      IceLayersClearedAnswer2: int(c[2]),
      IceLayersClearedAnswer3: int(c[3]),
    };
  },

  guesstimateAnswer: (value) => ({ TypeString: KIP + 'ClientGuesstimateAnswer', ClientGuesstimateAnswerValue: num(value) }),

  intermediateAnswer: (correct) => ({ TypeString: KIP + 'ClientChallengeIntermediateAnswer', Correct: bool(correct) }),

  // links: [{ from, to, correct }]
  linkingAnswer: (links) => ({
    TypeString: KIP + 'ClientLinkingAnswer',
    ClientLinkingCorrectAnswerCount: links.filter((l) => l.correct).length,
    ClientAnswers: links.map((l) => ({ FromID: str(l.from), ToID: str(l.to), Correct: bool(l.correct) })),
  }),

  // sorted: [{ id, bucket, correct }]
  sortingAnswer: (sorted) => ({
    TypeString: KIP + 'ClientSortingAnswer',
    ClientSortingCorrectAnswerCount: sorted.filter((s) => s.correct).length,
    SortingAnswers: sorted.map((s) => ({ AnswerID: str(s.id), AnswerBucketID: str(s.bucket), Correct: bool(s.correct) })),
  }),
};

// TypeString of every builder (for cross-checks).
export const PHONE_TO_GAME = Object.freeze([
  'InterfaceVersionMessage', 'ClientRequestPlayerIDMessage', 'DeviceInfoMessage', 'ClientPlayerProfileMessage',
  'ClientDisconnectMessage', 'ContinuePressedResponseMessage', 'StartGameButtonPressedResponseMessage',
  'ClientImageResourceContentTransferMessage', 'RequestResourceMessage', 'AllResourcesReceivedMessage',
  KIP + 'ClientRequestAvatarMessage', KIP + 'ClientConfirmAvatarMessage', KIP + 'ClientCategorySelectChoice',
  KIP + 'ClientCategorySelectOverride', KIP + 'ClientStopCategorySelectOverrideResponse', KIP + 'ClientEndOfGameFactCount',
  KIP + 'ClientPowerPlayChoice', KIP + 'ClientTriviaAnswer', KIP + 'ClientGuesstimateAnswer',
  KIP + 'ClientChallengeIntermediateAnswer', KIP + 'ClientLinkingAnswer', KIP + 'ClientSortingAnswer',
]);

// ---------------------------------------------------------------- validators

const isInt = (v) => Number.isInteger(v);
const isNum = (v) => typeof v === 'number' && Number.isFinite(v);
const isStr = (v) => typeof v === 'string';
const nonEmpty = (v) => typeof v === 'string' && v.length > 0;
const strOrNull = (v) => v === undefined || v === null || typeof v === 'string';
const isList = (v) => Array.isArray(v);
const optList = (v) => v === undefined || v === null || Array.isArray(v);

function command(action, extra) {
  return (m) => {
    if (!isInt(m.action) || m.action === -1) return 'action';
    if (action !== null && m.action !== action) return 'action ' + m.action + ' != ' + action;
    return extra ? extra(m) : null;
  };
}

const duration = (m) => (isNum(m.QuestionDuration) && m.QuestionDuration > 0 ? null : 'QuestionDuration');

// Each rule returns null when valid, else a short reason.
const RULES = {
  InterfaceVersionMessage: (m) => (isStr(m.InterfaceVersion) ? null : 'InterfaceVersion null'),
  SessionStateMessage: (m) => (isInt(m.SessionID) && m.SessionID > 0 ? null : 'SessionID'),
  AssignPlayerIDAndSlotMessage: (m) =>
    (isInt(m.PlayerID) && m.PlayerID >= 0 && isInt(m.SlotID) && m.SlotID >= 0 && isInt(m.UDPPortOffset) && m.UDPPortOffset >= 0
      ? null : 'ids'),
  DisconnectCommandMessage: () => null,
  ClientOnlineStateMessage: () => null,
  JoinLeaveMessage: () => null,
  PlayerJoinedMessage: (m) =>
    (isInt(m.CurrentPlayerID) && m.CurrentPlayerID !== -1 && isInt(m.SlotID) && m.SlotID !== -1 ? null : 'ids'),
  PlayerNameQuizStateMessage: (m) => (isStr(m.PlayerName) && isInt(m.PlayerID) && m.PlayerID >= 0 ? null : 'name'),
  PlayerLeftMessage: (m) => (isInt(m.PlayerID) && m.PlayerID !== -1 ? null : 'PlayerID'),
  RejoiningClientOwnProfileMessage: (m) => (nonEmpty(m.Name) && strOrNull(m.PortraitGUID) && strOrNull(m.AvatarID) ? null : 'profile'),
  ClientGameIDMessage: (m) => (nonEmpty(m.GameID) ? null : 'GameID'),
  ResourceRequirementsMessage: () => null,
  ImageResourceContentTransferMessage: (m) =>
    (isInt(m.TransferID) && m.TransferID >= 1 && nonEmpty(m.ImageGUID) ? null : 'transfer'),

  ClientQuizCommandMessage: command(null),
  ClientHoldingScreenCommandMessage: command(ACTION.HoldingScreen, (m) => {
    if (!strOrNull(m.HoldingScreenText)) return 'text';
    if (!isInt(m.HoldingScreenType) || m.HoldingScreenType === HOLDING.NONE) return 'type';
    return null;
  }),
  ClientEndOfGameFactCommandMessage: command(ACTION.EndOfGameFact, (m) => (isInt(m.FactNumber) ? null : 'FactNumber')),

  [KIP + 'ServerAvatarStatusMessage']: (m) => (nonEmpty(m.AvatarID) ? null : 'AvatarID'),
  [KIP + 'ServerAvatarRequestResponseMessage']: (m) => (nonEmpty(m.AvatarID) && isStr(m.RequestID) ? null : 'avatar'),
  [KIP + 'ServerColourMessage']: () => null,
  [KIP + 'ServerCategorySelectChoices']: (m) => (isList(m.CategoryChoices) ? null : 'CategoryChoices'),
  [KIP + 'ServerRequestCategorySelectChoice']: () => null,
  [KIP + 'ServerBeginCategorySelectOverride']: (m) => (isNum(m.DurationSeconds) ? null : 'DurationSeconds'),
  [KIP + 'ServerStopCategorySelectOverride']: () => null,
  [KIP + 'ServerCategorySelectOverrideSuccess']: () => null,
  [KIP + 'ServerRequestEndOfGameFactCount']: () => null,
  [KIP + 'ServerBeginPowerPlayPhase']: (m) => (isList(m.PowerPlays) && optList(m.PowerPlayPlayers) ? null : 'PowerPlays'),
  [KIP + 'ServerRequestPowerPlayChoice']: () => null,
  [KIP + 'ServerBeginTriviaAnsweringPhase']: (m) =>
    (isList(m.Answers) && optList(m.PowerPlays) && optList(m.PowerPlayPlayers) ? duration(m) : 'Answers'),
  [KIP + 'ServerBeginGuesstimateAnsweringPhase']: (m) =>
    (isNum(m.MinimumValue) && isNum(m.MaximumValue) && m.MaximumValue > m.MinimumValue ? duration(m) : 'range'),
  [KIP + 'ServerRequestGuesstimateAnswer']: () => null,
  [KIP + 'ServerBeginSortingAnsweringPhase']: (m) =>
    (isList(m.SortingAnswers) && isStr(m.LeftBucketID) && isStr(m.RightBucketID) ? duration(m) : 'SortingAnswers'),
  [KIP + 'ServerRequestSortingAnswer']: () => null,
  [KIP + 'ServerBeginLinkingAnsweringPhase']: (m) => (isList(m.LinkingAnswers) ? duration(m) : 'LinkingAnswers'),
  [KIP + 'ServerRequestLinkingAnswer']: () => null,
};

export const GAME_TO_PHONE = Object.freeze(Object.keys(RULES));

// null when the message is valid and known, else the reason it is dropped.
export function checkGameMessage(m) {
  if (!m || typeof m !== 'object' || Array.isArray(m)) return 'not an object';
  if (typeof m.TypeString !== 'string') return 'no TypeString';
  const rule = RULES[m.TypeString];
  if (!rule) return 'unknown type ' + m.TypeString;
  const why = rule(m);
  return why ? m.TypeString + ': ' + why : null;
}

export function isValidGameMessage(m) {
  return checkGameMessage(m) === null;
}

// Short name without the namespace prefix.
export function shortType(t) {
  return typeof t === 'string' && t.startsWith(KIP) ? t.slice(KIP.length) : t;
}
