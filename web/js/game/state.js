// game.state and small value helpers.

import { AVATARS } from '../net/messages.js';

export const NAME_MAX = 12;
// Any non-empty card id is accepted by the game; the app's values are unknown.
export const CARD_ID = 'CARD_1';

// Cut a string to at most n code points.
export function clampText(s, n) {
  const str = s === undefined || s === null ? '' : String(s);
  const cps = Array.from(str);
  return cps.length <= n ? str : cps.slice(0, n).join('');
}

export function isAvatarId(id) {
  return AVATARS.includes(id);
}

// Unity Color (floats 0..1) or Color32 (ints 0..255) to [r, g, b] 0..255, or null.
export function colourOf(c, bytes = false) {
  if (!c || typeof c !== 'object') return null;
  const parts = [c.r, c.g, c.b];
  if (!parts.every((v) => typeof v === 'number' && Number.isFinite(v))) return null;
  const scale = bytes ? 1 : 255;
  return parts.map((v) => Math.max(0, Math.min(255, Math.round(v * scale))));
}

// Theme from a message with BackgroundTint / PrimaryTint / SecondaryTint.
// All-black tints (challenge rounds) mean "keep the previous theme": null.
export function themeOf(m) {
  const background = colourOf(m.BackgroundTint);
  const primary = colourOf(m.PrimaryTint);
  const secondary = colourOf(m.SecondaryTint);
  if (!background || !primary || !secondary) return null;
  const black = [background, primary, secondary].every((c) => c[0] + c[1] + c[2] === 0);
  return black ? null : { background, primary, secondary };
}

export function createGameState() {
  return {
    phase: 'none', // 'none' | 'lobby' | 'game'
    playerId: -1,
    slotId: -1,
    roundType: -1,
    theme: null, // { background, primary, secondary } as [r, g, b]
    profile: { name: '', avatarId: '', portraitUrl: null, portraitGuid: '' },
    avatars: Object.fromEntries(AVATARS.map((a) => [a, true])), // id -> available
    overrideUsed: false,
    connected: false,
    online: false,
    gameId: '',
    // other players: [{ playerId, slotId, name }]
    players: [],
  };
}

export function rosterJoined(state, m) {
  const id = m.CurrentPlayerID;
  const old = Number.isInteger(m.OldPlayerID) ? m.OldPlayerID : id;
  const prev = state.players.find((p) => p.playerId === id || p.playerId === old);
  const name = prev ? prev.name : '';
  state.players = state.players.filter((p) => p.playerId !== id && p.playerId !== old);
  state.players.push({ playerId: id, slotId: m.SlotID, name });
  state.players.sort((a, b) => a.slotId - b.slotId);
}

export function rosterName(state, m) {
  const p = state.players.find((x) => x.playerId === m.PlayerID);
  if (p) p.name = m.PlayerName;
  else state.players.push({ playerId: m.PlayerID, slotId: -1, name: m.PlayerName });
}

export function rosterLeft(state, m) {
  state.players = state.players.filter((p) => p.playerId !== m.PlayerID);
}
