# Phone page logic layer

Modules:

- `web/js/util/`: `emitter.js`, `clock.js` (real clock and a fake one with `advance`), `storage.js` (`kip.` prefix, in-memory fallback), `log.js` (ring buffer).
- `web/js/net/`: `params.js` (QR fragment), `sdp.js` (answer SDP), `frames.js` (text and chunked binary frames of the bridge contract), `messages.js` (Knowledge is Power builders and validators), `link.js` (one session: hello, pings, timeouts, chunked sends), `transport.js` (the only module that touches browser APIs), `content.js` (portrait upload, downloads, blob store), `resources.js` (requirements handshake).
- `web/js/game/`: `device.js`, `profile.js` (UID, last join, saved profile and portrait), `state.js`, `machine.js` (views, outgoing messages, phone-side countdowns), `game.js` (`createGame`).

UI units use only `createGame`. Tests: `node --test web/test/net web/test/game web/test/util`.

The message flow is in `docs/notes/phone-flow.md`, the join in `docs/notes/protocol.md`.

## Knowledge is Power changes to the shared layer

The frame contract with the bridge is unchanged (text `msg` frames on ID -7503, control frames, chunked binaries).

1. `messages.js` is new: interface version `KIP_2016-11-14-1222`, the `KnowledgeIsPower.` prefix, builders for every phone message and validators for every game message the page handles.
2. Join: after `InterfaceVersionMessage` and `SessionStateMessage` the page echoes `InterfaceVersionMessage`, then sends `ClientRequestPlayerIDMessage` (That's You! sent only the second).
3. `content.js`: the only upload is the portrait (ImgType 2): header, binary, then `ClientPlayerProfileMessage`. There is no `TrophyPhotoFXInfoMessage` in this game; the photo and drawing uploads are gone. Portrait thumbnails are not used (the validator drops them).
4. `profile.js`: the profile is name, avatar and portrait. A new SessionID forgets the player id, portrait id and "profile done" but keeps the name, avatar and portrait picture as suggestions, so a known player only confirms.
5. `resources.js` is unchanged; it answers an empty list too, as the game needs.
6. Handshake fallback: the game sends `InterfaceVersionMessage` and `SessionStateMessage` once per UDP join, and the bridge keeps a phone's UDP connection when the page reconnects, so a reattached page never gets them again. If they have not arrived 4 s after `joined`, the page sends its echo and `ClientRequestPlayerIDMessage` anyway (with the SessionID of an earlier link of this page load, or none: the saved profile then stays as it is). The 20 s assignment timeout still applies.

## Phone-side timers (machine.js)

The game never times a phone out. The machine runs:

- Trivia: `QuestionDuration`, then `ChosenAnswerDisplayIndex -1`, `AnswerTime = QuestionDuration` with the obstacle stats reported so far.
- Linking and Sorting: `QuestionDuration`, then the links or sorted items made so far. They also submit as soon as everything is linked or sorted.
- Guesstimate: `QuestionDuration` or `ServerRequestGuesstimateAnswer`, whichever comes first.
- Category pick and power play pick: 15 s after the game's request (a guess; the game's own limit is unknown), then a random topic or the first power play with its first allowed target(s).
- POWER PICK window: `DurationSeconds`.
- Avatar request: no reply within 5 s frees the request.

A running phase survives a reconnect (its timer submits on the new link); leaving or a refusal ends it. While an answer is open, `LOOK_AT_TV` or `REJOIN` holding screens submit what there is first.

## Older deviations kept from the That's You! page

1. `params.js` is stricter: `u` and `w` must use the ICE character set `[A-Za-z0-9+/]`, and `t` must be printable ASCII with no spaces.
2. Timeouts while joining or during the handshake show the `nogame` popup only until this page load has received a `joined` frame. After that the page shows `failed` and reconnects.
3. `bye` with reason `shutdown` also sets `lastJoin.active` to false, so a reload does not auto-join a game that has quit.
4. `createGame` accepts optional extras for tests and integration: `device`, `uuid`, `random`, `makeUrl`/`revokeUrl`, `visibility`, `timing`/`linkTiming` and `machineTiming`. It also exposes `wake()`, `uid` and `destroy()`.
5. Text frame cap: received text frames over 65536 UTF-8 bytes are dropped.
6. Reassembly: when a fifth transfer starts while 4 are still partial, the oldest partial is abandoned and logged.
7. Memory caps against a broken game: the blob store keeps at most 120 entries (required ones are skipped by LRU eviction until twice the capacity); at most 64 download headers and 8 header-less binaries wait at once, with 60 s and 10 s expiry.
