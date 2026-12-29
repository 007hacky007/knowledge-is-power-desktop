// Screen state machine: turns validated game messages and player actions into
// views and outgoing messages. Connection handling (handshake, reconnects,
// popups) lives in game.js. Message flow: docs/notes/phone-flow.md.
//
// The game never times a phone out: it waits for every connected phone at
// every step. So every answering or picking phase runs its own countdown here
// and submits what the player has when it ends.

import { createEmitter } from '../util/emitter.js';
import { nullLog } from '../util/log.js';
import {
  build, ACTION, HOLDING, ROUND, POWER, TARGET, AVATARS, FACT_COUNT, shortType,
} from '../net/messages.js';
import {
  createGameState, clampText, isAvatarId, NAME_MAX, CARD_ID, colourOf, themeOf, rosterJoined, rosterName, rosterLeft,
} from './state.js';

// Phone-side limits for steps the game does not time (guesses, see the report).
export const TIMING = Object.freeze({
  categoryPickMs: 15000,
  powerPlayPickMs: 15000,
  avatarReplyMs: 5000,
});

const HOLDING_VARIANT = {
  [HOLDING.BLANK]: 'blank',
  [HOLDING.LOOK_AT_TV]: 'look-at-tv',
  [HOLDING.WAITING_FOR_NEW_JOINERS]: 'wait',
  [HOLDING.CUSTOM_MESSAGE]: 'custom',
  [HOLDING.REJOIN]: 'rejoin',
  [HOLDING.GET_READY]: 'get-ready',
};

const str = (v) => (typeof v === 'string' ? v : '');
const int = (v, d = 0) => (Number.isInteger(v) ? v : d);
const list = (v) => (Array.isArray(v) ? v : []);

// Power plays that put obstacles on the phone, as their parts.
export const EFFECT_PARTS = Object.freeze({
  [POWER.Freeze]: ['ice'],
  [POWER.Bomb]: ['bombs'],
  [POWER.Paint]: ['gloop'],
  [POWER.Overload]: ['nibblers'], // the game's Conceal power is type 6
  [POWER.Mask]: ['nibblers'],
  [POWER.GloopFreeze]: ['gloop', 'ice'],
  [POWER.FreezeBomb]: ['ice', 'bombs'],
  [POWER.GloopNibblers]: ['gloop', 'nibblers'],
});

// Targets the player picks themselves; the others are fixed by the game.
export function targetIsChosen(target) {
  return target === TARGET.Others || target === TARGET.Any || target === TARGET.AnyOthers || target === TARGET.MultipleOthers;
}

export function playersOf(m) {
  return list(m.PowerPlayPlayers).filter((p) => p && Number.isInteger(p.SlotIndex)).map((p) => ({
    slot: p.SlotIndex,
    name: str(p.Name),
    imageGuid: /^0{8}-0{4}-0{4}-0{4}-0{12}$/.test(str(p.ImageGUID)) ? '' : str(p.ImageGUID),
    colour: colourOf(p.Colour, true),
    self: !!p.Self,
    away: !!p.Away,
  }));
}

export function powerSlotsOf(m) {
  return list(m.PowerPlays).filter((p) => p && Number.isInteger(p.DisplayIndex)).map((p) => ({
    index: p.DisplayIndex,
    type: int(p.PowerType, -1),
    target: int(p.PowerTarget, -1),
    targets: list(p.PowerPlayTargets).filter(Number.isInteger),
    targetCount: int(p.TargetCount, -1),
    isNew: !!p.New,
  })).filter((s) => s.type !== POWER.Empty).sort((a, b) => a.index - b.index);
}

// The automatic pick when the player lets the timer run out.
export function defaultPowerPlay(slots) {
  const s = slots[0];
  if (!s) return null;
  const n = Math.max(0, s.targetCount);
  return { slot: s.index, targets: targetIsChosen(s.target) ? s.targets.slice(0, Math.max(1, n)) : s.targets.slice() };
}

export function effectsOf(m, players) {
  return list(m.PowerPlays).filter((e) => e && Number.isInteger(e.PowerType)).map((e) => ({
    type: e.PowerType,
    count: Math.max(1, int(e.Count, 1)),
    parts: EFFECT_PARTS[e.PowerType] || [],
    culprits: list(e.Culprits).map((slot) => {
      const p = players.find((x) => x.slot === slot);
      return { slot, name: p ? p.name : '', imageGuid: p ? p.imageGuid : '' };
    }),
  }));
}

// deps: { clock, log, locale, profile, uploads, store, sendMsg(obj) -> bool,
//         deviceFields() -> DeviceInfo fields, uuid() }
export function createMachine(deps) {
  const { clock, log = nullLog, profile, uploads, store, sendMsg } = deps;
  const locale = deps.locale || 'en-GB';
  const uuid = deps.uuid || (() => String(Math.random()).slice(2));
  const timing = { ...TIMING, ...(deps.timing || {}) };
  const em = createEmitter({ onError: (e) => log.error('listener: ' + (e && e.stack || e)) });

  const state = createGameState();
  let view = { screen: 'connect', variant: '', data: { state: 'noparams' }, seq: 0 };
  let paused = false;
  let commandViewThisConnection = false;

  let draft = null; // { name, avatarId, jpeg, portraitUrl }
  let avatarReq = null; // { id, requestId, timer }
  let phase = null; // current answering or picking phase, see the handlers
  let phaseTimer = null;
  let category = null; // survives from the choices to the override result

  // ---------------------------------------------------------------- output

  function setView(screen, variant, data, fromCommand = false) {
    view = { screen, variant: variant || '', data: data || {}, seq: view.seq + 1 };
    if (fromCommand) commandViewThisConnection = true;
    em.emit('view', view);
  }

  function holding(variant, data, fromCommand = false) {
    setView('holding', variant, { text: '', ...data }, fromCommand);
  }

  function changed() {
    em.emit('state', state);
  }

  function setPaused(on) {
    if (paused === on) return;
    paused = on;
    em.emit('overlays');
  }

  function clearPhaseTimer() {
    if (phaseTimer !== null) clock.clearTimeout(phaseTimer);
    phaseTimer = null;
  }

  // End the current phase (a new one starts or the connection ends).
  function endPhase() {
    clearPhaseTimer();
    phase = null;
  }

  function startTimer(ms, fn) {
    clearPhaseTimer();
    const my = phase;
    phaseTimer = clock.setTimeout(() => {
      phaseTimer = null;
      if (phase === my) fn();
    }, Math.max(0, ms));
  }

  const elapsed = (p) => Math.max(0, (clock.now() - p.startedAt) / 1000);
  const round2 = (s) => Math.round(s * 100) / 100;

  // ---------------------------------------------------------------- profile

  function avatarData() {
    return {
      avatars: AVATARS.map((id) => ({
        id,
        mine: id === state.profile.avatarId,
        available: id === state.profile.avatarId || state.avatars[id] !== false,
      })),
      pending: avatarReq ? avatarReq.id : '',
      taken: draft && draft.taken ? draft.taken : '',
    };
  }

  function showAvatar(fromCommand = false) {
    setView('avatar', '', avatarData(), fromCommand);
  }

  function portraitUrlFor(jpeg) {
    return store.put('local:portrait-draft', jpeg, { own: true });
  }

  function confirmData() {
    return { name: draft.name, avatarId: draft.avatarId, portraitUrl: draft.portraitUrl };
  }

  function nextProfileStep() {
    if (!draft.avatarId) showAvatar();
    else if (!draft.jpeg) setView('selfie', '', { avatarId: draft.avatarId, facing: 'user' });
    else if (!draft.name) setView('name', '', { name: '', maxLength: NAME_MAX });
    else setView('confirm', '', confirmData());
  }

  function requestAvatar(id) {
    if (avatarReq) return false;
    const requestId = uuid();
    if (!sendMsg(build.requestAvatar(requestId, id, true))) return false;
    avatarReq = { id, requestId, timer: null };
    avatarReq.timer = clock.setTimeout(() => {
      if (!avatarReq || avatarReq.requestId !== requestId) return;
      log.warn('no reply to the avatar request');
      avatarReq = null;
      if (view.screen === 'avatar') showAvatar();
    }, timing.avatarReplyMs);
    return true;
  }

  function editProfile() {
    sendMsg(build.deviceInfo(deps.deviceFields()));
    const saved = profile.saved();
    draft = {
      name: clampText(saved.name, NAME_MAX),
      avatarId: '',
      jpeg: saved.portrait && saved.portrait.length ? saved.portrait : null,
      portraitUrl: null,
      taken: '',
    };
    if (draft.jpeg) draft.portraitUrl = portraitUrlFor(draft.jpeg);
    state.profile = { ...state.profile, avatarId: '' };
    changed();
    // A known player gets their avatar back if it is free, then the confirm screen.
    if (isAvatarId(saved.avatarId) && draft.jpeg && draft.name && state.avatars[saved.avatarId] !== false) {
      requestAvatar(saved.avatarId);
    }
    showAvatar(true);
  }

  function onAvatarStatus(m) {
    if (!isAvatarId(m.AvatarID)) return;
    if (m.AvatarID === state.profile.avatarId) return; // ours; the game reports it taken
    state.avatars[m.AvatarID] = !!m.Available;
    changed();
    if (view.screen === 'avatar') showAvatar();
  }

  function onAvatarReply(m) {
    if (!avatarReq || m.RequestID !== avatarReq.requestId) {
      log.debug('avatar reply for another request');
      return;
    }
    clock.clearTimeout(avatarReq.timer);
    const id = avatarReq.id;
    avatarReq = null;
    if (!m.Available || m.AvatarID !== id) {
      state.avatars[id] = false;
      if (draft) draft.taken = id;
      changed();
      if (view.screen === 'avatar') showAvatar();
      return;
    }
    sendMsg(build.confirmAvatar(id));
    const old = state.profile.avatarId;
    if (old && old !== id) {
      // Give the old one back (Request:false); not verified against the game.
      sendMsg(build.requestAvatar(uuid(), old, false));
      state.avatars[old] = true;
    }
    state.avatars[id] = false;
    state.profile = { ...state.profile, avatarId: id };
    changed();
    if (!draft) draft = { name: '', avatarId: '', jpeg: null, portraitUrl: null, taken: '' };
    draft.avatarId = id;
    draft.taken = '';
    if (view.screen === 'avatar') nextProfileStep();
  }

  const profileActions = {
    pickAvatar(id) {
      if (view.screen !== 'avatar' || !isAvatarId(id)) return;
      if (id === state.profile.avatarId) {
        draft.avatarId = id;
        nextProfileStep();
        return;
      }
      if (state.avatars[id] === false) return;
      if (draft) draft.taken = '';
      if (requestAvatar(id)) showAvatar();
    },
    profilePhoto({ jpeg } = {}) {
      if (!(jpeg instanceof Uint8Array) || jpeg.length === 0) {
        log.warn('no portrait');
        return;
      }
      if (!draft) return;
      draft.jpeg = jpeg;
      draft.portraitUrl = portraitUrlFor(jpeg);
      nextProfileStep();
    },
    profileName(name) {
      const n = clampText(String(name === undefined || name === null ? '' : name).trim(), NAME_MAX);
      if (!n || !draft) {
        log.warn('empty name ignored');
        return;
      }
      draft.name = n;
      nextProfileStep();
    },
    profileEdit(step) {
      if (!draft) return;
      if (step === 'avatar') showAvatar();
      else if (step === 'photo') setView('selfie', '', { avatarId: draft.avatarId, facing: 'user' });
      else if (step === 'name') setView('name', '', { name: draft.name, maxLength: NAME_MAX });
      else log.warn('unknown profile step ' + step);
    },
    profileConfirm() {
      const d = draft;
      if (!d || !d.name || !d.avatarId || d.avatarId !== state.profile.avatarId || !d.jpeg) {
        log.warn('profile incomplete');
        return;
      }
      const msg = build.clientPlayerProfile({ name: d.name, locale, cardId: CARD_ID });
      const up = uploads.portrait({ jpeg: d.jpeg, profile: msg });
      if (!up) return;
      profile.saveProfile({ name: d.name, avatarId: d.avatarId, portraitId: up.guid, jpeg: d.jpeg });
      state.profile = { name: d.name, avatarId: d.avatarId, portraitUrl: store.url(up.guid), portraitGuid: up.guid };
      changed();
      holding('wait');
    },
  };

  // Called after SessionStateMessage with the result of the session check.
  function onSession() {
    const s = profile.saved();
    let portraitUrl = null;
    if (s.profileDone && s.portrait && s.portraitId) portraitUrl = store.put(s.portraitId, s.portrait, { own: true });
    state.profile = {
      name: s.profileDone ? s.name : '',
      avatarId: s.profileDone ? s.avatarId : '',
      portraitUrl,
      portraitGuid: s.profileDone ? s.portraitId : '',
    };
    changed();
  }

  function onRejoinProfile(m) {
    const s = profile.saved();
    const guid = str(m.PortraitGUID);
    let url = guid ? store.url(guid) : null;
    if (!url && guid && s.portrait && (s.portraitId === guid || !s.portraitId)) url = store.put(guid, s.portrait, { own: true });
    const avatarId = isAvatarId(m.AvatarID) ? m.AvatarID : state.profile.avatarId;
    state.profile = { name: m.Name, avatarId, portraitUrl: url || state.profile.portraitUrl, portraitGuid: guid };
    if (avatarId) state.avatars[avatarId] = false;
    profile.saveProfile({ name: m.Name, avatarId, portraitId: guid, jpeg: null });
    changed();
  }

  // ---------------------------------------------------------------- category select

  function categoryData() {
    const c = category;
    return {
      choices: c.choices,
      canPick: c.canPick && !c.sent,
      sent: c.sent,
      chosen: c.chosen,
      startedAt: c.startedAt,
      duration: c.duration,
      initial: c.initial,
      overrideDuration: c.overrideDuration,
      overrideSent: c.overrideSent,
      result: c.result,
      by: c.by,
    };
  }

  function showCategory(variant, fromCommand = false) {
    if (category) setView('category', variant, categoryData(), fromCommand);
  }

  function chooseCategory(index) {
    const c = category;
    if (!c || c.sent || !c.choices.some((x) => x.index === index)) return;
    c.chosen = index;
    if (!c.canPick) { // the host still talks: keep the choice until the game asks
      showCategory('choose');
      return;
    }
    c.sent = true;
    if (phase && phase.kind === 'category') endPhase();
    sendMsg(build.categoryChoice(index));
    showCategory('choose');
  }

  function onCategoryChoices(m) {
    endPhase();
    const theme = themeOf(m);
    if (theme) state.theme = theme;
    changed();
    category = {
      choices: list(m.CategoryChoices).map((c, i) => ({
        index: i, text: str(c && c.DisplayText), colour: colourOf(c && c.Colour), type: int(c && c.ChoiceType, -1),
        door: int(c && c.DoorIndex, i),
      })),
      canPick: false,
      chosen: -1,
      sent: false,
      startedAt: 0,
      duration: 0,
      initial: '',
      overrideDuration: 0,
      overrideSent: false,
      overrideAt: 0,
      result: '',
      by: '',
    };
    showCategory('choose', true);
  }

  function onRequestCategory() {
    if (!category) {
      log.warn('category request without choices');
      return;
    }
    category.canPick = true;
    if (category.chosen >= 0) {
      category.sent = true;
      sendMsg(build.categoryChoice(category.chosen));
      showCategory('choose', true);
      return;
    }
    category.startedAt = clock.now();
    category.duration = timing.categoryPickMs / 1000;
    phase = { kind: 'category' };
    startTimer(timing.categoryPickMs, () => {
      const n = category ? category.choices.length : 0;
      if (n) chooseCategory(category.choices[Math.floor((deps.random || Math.random)() * n) % n].index);
    });
    showCategory('choose', true);
  }

  function onBeginOverride(m) {
    endPhase();
    if (!category) onCategoryChoices({ CategoryChoices: [] });
    const c = category;
    c.initial = str(m.InitialCategorySelectChoice);
    c.overrideDuration = Math.max(0, Number(m.DurationSeconds) || 0);
    c.overrideAt = clock.now();
    c.startedAt = c.overrideAt;
    c.duration = c.overrideDuration;
    c.overrideSent = false;
    c.result = state.overrideUsed ? 'closed' : '';
    phase = { kind: 'override' };
    startTimer(c.overrideDuration * 1000, () => {
      if (category && !category.overrideSent) {
        category.result = 'closed';
        showCategory('override');
      }
    });
    showCategory('override', true);
  }

  function powerPick() {
    const c = category;
    if (!c || !phase || phase.kind !== 'override' || c.overrideSent || c.result) return;
    const held = round2(Math.max(0, (clock.now() - c.overrideAt) / 1000));
    if (!sendMsg(build.categoryOverride(held))) return;
    c.overrideSent = true;
    c.result = 'attempting';
    state.overrideUsed = true;
    changed();
    showCategory('override');
  }

  function onStopOverride() {
    const sent = !!(category && category.overrideSent);
    if (phase && phase.kind === 'override') endPhase();
    sendMsg(build.stopOverrideResponse(sent));
    if (category && sent && category.result === 'attempting') {
      showCategory('override', true); // the success message follows
      return;
    }
    if (category && (category.result === 'accepted' || category.result === 'rejected')) return;
    category = null;
    holding('look-at-tv', {}, true);
  }

  function onOverrideSuccess(m) {
    if (!category) return;
    if (m.CategorySelectOverrideSuccess) {
      category.result = 'accepted';
      category.by = '';
    } else {
      category.result = 'rejected';
      category.by = str(m.CategorySelectOverridePlayerName);
    }
    showCategory('override', true);
  }

  // ---------------------------------------------------------------- power plays

  function powerData() {
    return {
      slots: phase.slots,
      players: phase.players,
      canPick: phase.canPick && !phase.sent,
      startedAt: phase.startedAt,
      duration: phase.duration,
    };
  }

  function onBeginPowerPlays(m) {
    endPhase();
    state.roundType = int(m.RoundType, state.roundType);
    phase = {
      kind: 'powerplay', slots: powerSlotsOf(m), players: playersOf(m), canPick: false, sent: false, startedAt: 0, duration: 0,
    };
    changed();
    setView('powerplay', '', powerData(), true);
  }

  function sendPowerPlay(slot, targets) {
    const p = phase;
    if (!p || p.kind !== 'powerplay' || p.sent || !p.canPick) return false;
    const s = p.slots.find((x) => x.index === slot);
    if (!s) return false;
    let chosen = Array.isArray(targets) ? targets.filter((t) => s.targets.includes(t)) : [];
    chosen = [...new Set(chosen)];
    if (targetIsChosen(s.target)) {
      const need = Math.max(1, Math.min(s.targetCount, s.targets.length));
      if (chosen.length !== need) return false;
    } else {
      chosen = s.targets.slice();
    }
    p.sent = true;
    clearPhaseTimer();
    sendMsg(build.powerPlayChoice(slot, chosen));
    holding('wait');
    return true;
  }

  function onRequestPowerPlay() {
    if (!phase || phase.kind !== 'powerplay') {
      log.warn('power play request without a phase');
      return;
    }
    const p = phase;
    if (p.slots.length === 0) {
      // Nothing to play; answer so the game does not wait (empty choice, a guess).
      p.sent = true;
      sendMsg(build.powerPlayChoice(-1, []));
      holding('wait', {}, true);
      return;
    }
    p.canPick = true;
    p.startedAt = clock.now();
    p.duration = timing.powerPlayPickMs / 1000;
    startTimer(timing.powerPlayPickMs, () => {
      const d = defaultPowerPlay(p.slots);
      if (d) sendPowerPlay(d.slot, d.targets);
    });
    setView('powerplay', '', powerData(), true);
  }

  // ---------------------------------------------------------------- trivia

  function emptyStats() {
    return { bombs: 0, wrong: 0, paintTotal: 0, paint: [0, 0, 0, 0], iceTotal: 0, ice: [0, 0, 0, 0] };
  }

  function cleanStats(s) {
    const o = s && typeof s === 'object' ? s : {};
    const n = (v) => (Number.isInteger(v) && v >= 0 ? v : 0);
    const four = (a) => [0, 1, 2, 3].map((i) => n(Array.isArray(a) ? a[i] : 0));
    return {
      bombs: n(o.bombs), wrong: n(o.wrong), paintTotal: n(o.paintTotal), paint: four(o.paint), iceTotal: n(o.iceTotal), ice: four(o.ice),
    };
  }

  function sendTrivia(index, time) {
    const p = phase;
    const s = p.stats;
    p.sent = true;
    clearPhaseTimer();
    sendMsg(build.triviaAnswer({
      index,
      time,
      ...s,
      paintCleared: s.paintTotal > 0 && s.paint.some((v) => v >= s.paintTotal),
      iceCleared: s.iceTotal > 0 && s.ice.some((v) => v >= s.iceTotal),
    }));
  }

  function onBeginTrivia(m) {
    endPhase();
    const theme = themeOf(m);
    if (theme) state.theme = theme;
    state.roundType = int(m.RoundType, state.roundType);
    changed();
    const players = playersOf(m);
    const final = m.RoundType === ROUND.FinalRound;
    const answers = list(m.Answers).filter((a) => a && Number.isInteger(a.DisplayIndex))
      .sort((a, b) => a.DisplayIndex - b.DisplayIndex)
      .map((a) => ({ index: a.DisplayIndex, text: str(a.DisplayText), ...(final ? { correct: !!a.IsCorrect } : {}) }));
    const duration = Number(m.QuestionDuration);
    phase = { kind: 'trivia', duration, startedAt: clock.now(), stats: emptyStats(), sent: false, answers };
    startTimer(duration * 1000, () => {
      sendTrivia(-1, duration);
      holding('look-at-tv');
    });
    setView('trivia', final ? 'final' : '', {
      questionId: str(m.QuestionID),
      question: str(m.QuestionText),
      answers,
      duration,
      startedAt: phase.startedAt,
      effects: effectsOf(m, players),
      final,
    }, true);
  }

  const triviaActions = {
    triviaProgress(stats) {
      if (phase && phase.kind === 'trivia' && !phase.sent) phase.stats = cleanStats(stats);
    },
    triviaAnswer(index, stats) {
      const p = phase;
      if (!p || p.kind !== 'trivia' || p.sent) return;
      if (!p.answers.some((a) => a.index === index)) return;
      if (stats) p.stats = cleanStats(stats);
      sendTrivia(index, round2(Math.min(p.duration, elapsed(p))));
      holding('sent');
    },
  };

  // ---------------------------------------------------------------- linking and sorting

  function onBeginLinking(m) {
    endPhase();
    const items = list(m.LinkingAnswers).map((a, i) => ({
      index: i,
      text: str(a && a.DisplayText),
      id: str(a && a.AnswerID),
      match: int(a && a.MatchIndex, -1),
      side: a && a.Direction === 2 ? 'b' : 'a',
    }));
    const duration = Number(m.QuestionDuration);
    phase = { kind: 'linking', question: str(m.QuestionText), items, links: [], sent: false, startedAt: clock.now(), duration };
    startTimer(duration * 1000, () => submitLinking(true));
    setView('linking', '', linkingData(), true);
  }

  function linkingData() {
    const p = phase;
    return {
      question: p.question,
      items: p.items.map(({ index, text, side, match }) => ({ index, text, side, match })),
      links: p.links.map((l) => ({ from: l.fromIndex, to: l.toIndex })),
      startedAt: p.startedAt,
      duration: p.duration,
    };
  }

  function submitLinking(timeout) {
    const p = phase;
    if (!p || p.kind !== 'linking' || p.sent) return;
    p.sent = true;
    clearPhaseTimer();
    sendMsg(build.linkingAnswer(p.links));
    holding(timeout ? 'look-at-tv' : 'sent');
  }

  function onBeginSorting(m) {
    endPhase();
    const items = list(m.SortingAnswers).map((a, i) => ({
      index: i, text: str(a && a.DisplayText), id: str(a && a.AnswerID), direction: int(a && a.AnswerDirection, 0),
    }));
    const duration = Number(m.QuestionDuration);
    phase = {
      kind: 'sorting',
      question: str(m.QuestionText),
      items,
      left: { label: str(m.LeftBucketLabel), id: str(m.LeftBucketID) },
      right: { label: str(m.RightBucketLabel), id: str(m.RightBucketID) },
      sorted: [],
      sent: false,
      startedAt: clock.now(),
      duration,
    };
    startTimer(duration * 1000, () => submitSorting(true));
    setView('sorting', '', sortingData(), true);
  }

  function sortingData() {
    const p = phase;
    return {
      question: p.question,
      left: { label: p.left.label },
      right: { label: p.right.label },
      items: p.items.map(({ index, text }) => ({ index, text })),
      sorted: p.sorted.map((s) => ({ index: s.index, side: s.side })),
      startedAt: p.startedAt,
      duration: p.duration,
    };
  }

  function submitSorting(timeout) {
    const p = phase;
    if (!p || p.kind !== 'sorting' || p.sent) return;
    p.sent = true;
    clearPhaseTimer();
    sendMsg(build.sortingAnswer(p.sorted.map((s) => ({ id: s.id, bucket: s.bucket, correct: s.correct }))));
    holding(timeout ? 'look-at-tv' : 'sent');
  }

  const challengeActions = {
    // fromIndex and toIndex are item indices of the two sides, in any order.
    link(a, b) {
      const p = phase;
      if (!p || p.kind !== 'linking' || p.sent) return false;
      const x = p.items[a];
      const y = p.items[b];
      if (!x || !y || x.side === y.side) return false;
      if (p.links.some((l) => [l.fromIndex, l.toIndex].some((i) => i === a || i === b))) return false;
      const from = x.side === 'a' ? x : y;
      const to = x.side === 'a' ? y : x;
      const correct = from.match === to.index || to.match === from.index;
      p.links.push({ fromIndex: from.index, toIndex: to.index, from: from.id, to: to.id, correct });
      sendMsg(build.intermediateAnswer(correct));
      const total = Math.min(p.items.filter((i) => i.side === 'a').length, p.items.filter((i) => i.side === 'b').length);
      if (p.links.length >= total) submitLinking(false);
      return correct;
    },
    linkingDone() {
      submitLinking(false);
    },
    sortItem(index, side) {
      const p = phase;
      if (!p || p.kind !== 'sorting' || p.sent) return false;
      const item = p.items[index];
      if (!item || (side !== 'left' && side !== 'right')) return false;
      if (p.sorted.some((s) => s.index === index)) return false;
      const correct = item.direction === (side === 'left' ? 1 : 2);
      p.sorted.push({ index, side, id: item.id, bucket: side === 'left' ? p.left.id : p.right.id, correct });
      sendMsg(build.intermediateAnswer(correct));
      if (p.sorted.length >= p.items.length) submitSorting(false);
      return correct;
    },
  };

  // ---------------------------------------------------------------- guesstimate

  function onBeginGuesstimate(m) {
    endPhase();
    const min = Number(m.MinimumValue);
    const max = Number(m.MaximumValue);
    const interval = Number(m.Interval) > 0 ? Number(m.Interval) : 1;
    const duration = Number(m.QuestionDuration);
    const mid = min + Math.round((max - min) / 2 / interval) * interval;
    phase = { kind: 'guesstimate', min, max, interval, value: mid, sent: false, startedAt: clock.now(), duration };
    startTimer(duration * 1000, () => submitGuess(true));
    setView('guesstimate', '', {
      question: str(m.QuestionText), min, max, interval, unit: str(m.Unit), value: mid, startedAt: phase.startedAt, duration,
    }, true);
  }

  function snap(p, v) {
    const n = Number(v);
    if (!Number.isFinite(n)) return p.value;
    const steps = Math.round((Math.min(p.max, Math.max(p.min, n)) - p.min) / p.interval);
    return Math.min(p.max, round2(p.min + steps * p.interval));
  }

  function submitGuess(timeout) {
    const p = phase;
    if (!p || p.kind !== 'guesstimate' || p.sent) return;
    p.sent = true;
    clearPhaseTimer();
    sendMsg(build.guesstimateAnswer(p.value));
    holding(timeout ? 'look-at-tv' : 'sent');
  }

  const guessActions = {
    guessChanged(v) {
      if (phase && phase.kind === 'guesstimate' && !phase.sent) phase.value = snap(phase, v);
    },
    guessSubmit(v) {
      if (!phase || phase.kind !== 'guesstimate' || phase.sent) return;
      if (v !== undefined) phase.value = snap(phase, v);
      submitGuess(false);
    },
  };

  // ---------------------------------------------------------------- flow

  const flowActions = {
    continuePressed() {
      if (view.screen !== 'continue' || view.variant !== 'continue') return;
      sendMsg(build.continuePressed());
      holding('look-at-tv');
    },
    startPressed() {
      if (view.screen !== 'continue' || view.variant !== 'start') return;
      sendMsg(build.startGameButtonPressed());
      holding('look-at-tv');
    },
    chooseCategory,
    powerPick,
    choosePowerPlay: sendPowerPlay,
  };

  // ---------------------------------------------------------------- commands

  function baseCommand(m) {
    switch (m.action) {
      case ACTION.EditProfile: endPhase(); editProfile(); return;
      case ACTION.Idle: endPhase(); holding('wait', {}, true); return;
      case ACTION.EndOfGameMessage:
        endPhase();
        state.phase = 'lobby';
        state.overrideUsed = false;
        changed();
        setView('endgame', 'end', {}, true);
        return;
      case ACTION.Pause: setPaused(true); return;
      case ACTION.Unpause: setPaused(false); return;
      case ACTION.ContinueButton: endPhase(); setView('continue', 'continue', {}, true); return;
      case ACTION.StartGameButtonPrompt: endPhase(); setView('continue', 'start', {}, true); return;
      default:
        log.debug('command ' + m.action + ' ignored');
    }
  }

  function onHolding(m) {
    const type = m.HoldingScreenType;
    const variant = HOLDING_VARIANT[type] || 'look-at-tv';
    // While an answer is still open only LOOK_AT_TV and REJOIN end it (the
    // game moved on or this phone rejoined): submit what there is first, so
    // the game is never left waiting.
    if (phase && !phase.sent && ['trivia', 'linking', 'sorting', 'guesstimate'].includes(phase.kind)) {
      if (type !== HOLDING.LOOK_AT_TV && type !== HOLDING.REJOIN) return;
      if (phase.kind === 'trivia') sendTrivia(-1, phase.duration);
      else if (phase.kind === 'linking') submitLinking(true);
      else if (phase.kind === 'sorting') submitSorting(true);
      else submitGuess(true);
    }
    if (phase && phase.kind === 'override') return; // the stop message ends it
    if (phase && phase.kind === 'category' && view.screen === 'category') return;
    if (phase && phase.kind === 'powerplay' && !phase.sent && view.screen === 'powerplay') return;
    endPhase();
    if (category && view.screen === 'category' && (category.result === 'accepted' || category.result === 'rejected') && variant === 'look-at-tv') {
      return; // keep the Power Pick result in view
    }
    holding(variant, { text: str(m.HoldingScreenText) }, true);
  }

  function handle(m) {
    switch (shortType(m.TypeString)) {
      case 'ClientQuizCommandMessage':
        baseCommand(m);
        return true;
      case 'ClientHoldingScreenCommandMessage':
        onHolding(m);
        return true;
      case 'ClientEndOfGameFactCommandMessage':
        endPhase();
        setView('endgame', 'fact', { factNumber: m.FactNumber }, true);
        return true;
      case 'ServerRequestEndOfGameFactCount':
        sendMsg(build.endOfGameFactCount(FACT_COUNT));
        return true;
      case 'ServerAvatarStatusMessage': onAvatarStatus(m); return true;
      case 'ServerAvatarRequestResponseMessage': onAvatarReply(m); return true;
      case 'ServerColourMessage': {
        const theme = themeOf(m);
        if (theme) state.theme = theme;
        state.roundType = int(m.RoundType, state.roundType);
        changed();
        return true;
      }
      case 'ServerCategorySelectChoices': onCategoryChoices(m); return true;
      case 'ServerRequestCategorySelectChoice': onRequestCategory(); return true;
      case 'ServerBeginCategorySelectOverride': onBeginOverride(m); return true;
      case 'ServerStopCategorySelectOverride': onStopOverride(); return true;
      case 'ServerCategorySelectOverrideSuccess': onOverrideSuccess(m); return true;
      case 'ServerBeginPowerPlayPhase': onBeginPowerPlays(m); return true;
      case 'ServerRequestPowerPlayChoice': onRequestPowerPlay(); return true;
      case 'ServerBeginTriviaAnsweringPhase': onBeginTrivia(m); return true;
      case 'ServerBeginLinkingAnsweringPhase': onBeginLinking(m); return true;
      case 'ServerBeginSortingAnsweringPhase': onBeginSorting(m); return true;
      case 'ServerRequestLinkingAnswer': submitLinking(true); return true;
      case 'ServerRequestSortingAnswer': submitSorting(true); return true;
      case 'ServerBeginGuesstimateAnsweringPhase': onBeginGuesstimate(m); return true;
      case 'ServerRequestGuesstimateAnswer': submitGuess(true); return true;
      case 'ClientGameIDMessage':
        if (state.gameId !== m.GameID) state.overrideUsed = false;
        state.phase = 'game';
        state.gameId = m.GameID;
        changed();
        return true;
      case 'RejoiningClientOwnProfileMessage': onRejoinProfile(m); return true;
      case 'PlayerJoinedMessage': rosterJoined(state, m); changed(); return true;
      case 'PlayerNameQuizStateMessage': rosterName(state, m); changed(); return true;
      case 'PlayerLeftMessage': rosterLeft(state, m); changed(); return true;
      case 'ClientOnlineStateMessage': state.online = !!m.IsOnline; changed(); return true;
      case 'JoinLeaveMessage':
        return true;
      default:
        return false;
    }
  }

  // ---------------------------------------------------------------- connection hooks

  function onAssigned(m, first) {
    state.playerId = m.PlayerID;
    state.slotId = m.SlotID;
    state.connected = true;
    if (state.phase === 'none') state.phase = 'lobby';
    profile.setPlayerId(m.PlayerID);
    changed();
    if (first && !commandViewThisConnection) setView('joined', '', { playerId: m.PlayerID, slotId: m.SlotID });
  }

  // A running answer or pick phase survives a reconnect: the game may still
  // wait for this phone, so its timer still submits on the new link.
  function newConnection() {
    commandViewThisConnection = false;
    if (avatarReq) clock.clearTimeout(avatarReq.timer);
    avatarReq = null;
  }

  function setConnected(on) {
    if (state.connected === on) return;
    state.connected = on;
    changed();
  }

  // Back to the connect screen (disconnect, refusal, leave).
  function toConnect(connectState) {
    setPaused(false);
    endPhase();
    category = null;
    draft = null;
    if (avatarReq) clock.clearTimeout(avatarReq.timer);
    avatarReq = null;
    state.connected = false;
    changed();
    setView('connect', '', { state: connectState });
  }

  function showConnect(connectState) {
    setView('connect', '', { state: connectState });
  }

  return {
    get view() { return view; },
    get paused() { return paused; },
    state,
    on: (ev, fn) => em.on(ev, fn),
    handle,
    onSession,
    onAssigned,
    newConnection,
    setConnected,
    toConnect,
    showConnect,
    actions: { ...profileActions, ...triviaActions, ...challengeActions, ...guessActions, ...flowActions },
  };
}

