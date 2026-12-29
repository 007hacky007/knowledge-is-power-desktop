# Phone page

Static page that replaces the discontinued phone app. Vanilla ES modules, no
build step, no dependencies. Works in iOS Safari 16.4+ and Android Chrome 120+.

## Serving locally

- Neutral mode (no art, built-in English): `python3 -m http.server -d web 8088`,
  then open `http://127.0.0.1:8088/`.
- Art mode (the app's art, fonts, sounds and texts from your own APK):
  `python3 -m pipeline.build_web` writes `work/web-dist` (never committed),
  then `python3 -m http.server -d work/web-dist 8088`. The page reads
  `art/manifest.json` and `i18n/index.json`. `python3 -m pipeline.web_shots`
  screenshots every `#demo` screen at 390x844 into `work/web-shots`
  (`--neutral` for the committed page). Art styling is `css/art.css`
  (everything under `body.art`) and `js/ui/skin.js`.

`http://127.0.0.1` and `http://localhost` are secure contexts, so the camera and
the service worker work there. On a phone the page must be served over https.

## Fragment keys

- `#h=..&p=..&u=..&w=..&f=..&t=..` join parameters from the game's QR code
  (parsed by `js/net/params.js`; never sent anywhere).
- `#debug=1` shows the log overlay (can be combined with the join keys).
- `#log=1` also writes the log (including `rx`/`tx` message types) to the
  browser console; the playthrough harness uses it.
- `#demo` lists every demo screen; `#demo=<screen>[:<variant>]` renders one
  screen from its module's `demos` export without a connection.
  `&overlay=<id>[:<arg>]` adds an overlay: `popup:<reason>[:reconnect]`
  (reasons gamefull, version, onlyone, notallowed, failed, nogame, replaced,
  shutdown), `pause`, `leave`, `reconnecting`, `bad-connection`.
  Example: `#demo=holding:look-at-tv&overlay=pause`. Every screen has demos
  with data shaped like `docs/notes/phone-flow.md` (for example
  `#demo=trivia:ice-bombs`, `#demo=category:override`,
  `#demo=powerplay:targets`).

## Structure

- `index.html` (CSP, see the contract), `manifest.webmanifest`, `sw.js`,
  `icons/icon.svg`.
- `js/main.js` boot: i18n, assets, theme, service worker registration, then
  `game/game.js` and `camera/media.js` by dynamic import (a failure shows a
  plain error screen with `data-testid="boot-error"`).
- `js/ui/app.js` screen host: mounts the screen of `game.view`, keeps
  `document.body.dataset.screen / .variant / .overlay`, the nav bar (leave
  button on every screen except connect), the round theme (the
  `ServerColourMessage` tints as CSS variables `--bg`, `--bg-2`, `--accent`,
  `--accent-fg`, `--accent-2` on `.app`) and the overlays. Overlay priority,
  highest first: popup, leave, reconnecting, pause, bad-connection.
- Screens (`js/ui/screens/`): connect, joined, avatar, selfie, name, confirm,
  holding (look-at-tv, get-ready, wait, sent, rejoin, custom, blank),
  continue (continue, start), category (topics and POWER PICK), powerplay,
  trivia (with the obstacles), linking, sorting, guesstimate, endgame (end,
  fact).
- Pure screen logic in `js/ui/components/kip-logic.js` (obstacle layout and
  stats, nibbling, linking window, theme colours, power play texts); shared
  DOM pieces in `kip-ui.js` (countdown, faces, avatar badges).
- `js/ui/registry.js` maps every screen id to a dynamic import, so one broken
  module only breaks its own screen (`data-testid="screen-error"`).
- Screens get `ctx = { el, game, media, i18n, assets, h, icon, log, sound, overlay }`.
- Shared helpers: `ui/flick.js` (`attachFlick`), `ui/hold.js` (`attachHold`),
  `ui/icons.js` (our own SVG icons; in art mode the atlas sprite),
  `ui/sound.js` (optional, no-op without art, unlocked by the PLAY tap),
  `util/dom.js` (`h`, `clear`, `setText`, `clampCodePoints`, `byTestId`).
- CSS classes other screens may reuse (base.css): `stack`, `row`, `panel`,
  `card-panel`, `btn`, `btn-primary`, `btn-danger`, `btn-small`, `btn-icon`,
  `btn-big`, `title`, `text`, `small`, `game-text`, `pill`, `spinner`, `dots`,
  `badge-icon`, `text-field`. KiP screens: `css/play.css`.
- Selfie: `js/camera/` (square 512x512 portrait under 64000 bytes; the
  character's mask is described in `js/camera/README.md`).

## Safety rules

No `innerHTML`, `outerHTML`, `insertAdjacentHTML`, `document.write`, `eval`
or `new Function` anywhere: `web/test/lint` fails on them. Game strings go
through `textContent` only and are shown with `white-space: pre-line`.

## Art versus neutral

`js/assets/assets.js` reads `art/manifest.json` (to be written by a build
step; the format is still the one of the That's You! port). Missing or invalid -> neutral mode: system fonts,
high contrast dark theme tinted by the round colours, our own icons and English
texts. With the manifest `body.art` is set and CSS variables carry the fonts
(`--font-heading`, `--font-body`, `--font-text`) and images (`--art-table`,
`--art-polaroid`, ...). Sprite borders in the manifest are
`[left, right, top, bottom]` as in the atlas prefab.

`js/i18n/i18n.js` reads `i18n/index.json` and the picked language file; any
missing key falls back to our own English wording in `js/i18n/en.js`, then to
the key itself. Keys are the app's own (`appText_en` of the KiP app), so its
translations drop in; the end-of-game facts `KFC00001`..`KFC00070` only come
from those files (without them the fact card says the fact is on the TV).
Language pick: exact match, `es-*` (not `es-ES`) to `es-MX`,
`nb`/`nn` to `no`, language prefix, else English. Arabic switches to
right-to-left.

## Offline

`sw.js` precaches the files listed in `precache.json` (written by the build)
into `kip-<version>` and serves them cache-first; opening the page checks
`precache.json` in the background and swaps to a newer build for the next
load. Without `precache.json` (plain `web/`), it is network first with a
runtime cache fallback so development never serves stale files (a deliberate
deviation from the contract's cache-first rule, only in that mode).

## Test ids

connect `connect-play`; nav `leave`; leave overlay `leave-confirm`,
`leave-cancel`; popup `popup` (with `data-reason`), `popup-reconnect`,
`popup-close`; avatar `avatar-<ID>`; selfie `selfie-frame`, `shutter`, `flip`,
`retake`, `use`, `live-camera`, `open-camera`, `photo-file`, `no-camera`, `mask-edit`,
`mask-toggle`; name `name-input`, `name-next`; confirm
`profile-confirm`, `profile-edit-avatar`, `profile-edit-photo`,
`profile-edit-name`, `profile-portrait`; continue `continue`, `start` (press
and hold 2 s); category `category-<i>`, `power-pick`,
`chosen-topic`, `override-result`; power play `power-<i>`, `target-<slot>`,
`target-back`; trivia `question`, `answer-<i>`, `ice-<i>`, `gloop-<i>`,
`bomb-<n>`, `trivia-hint`; linking `link-<i>`, `link-counter`; sorting
`sort-card`, `bucket-left`, `bucket-right`, `sort-counter`; guesstimate
`guess-slider`, `guess-value`, `guess-submit`; endgame `fact-card`; all timed
screens `countdown`.

## Tests

`node --test web/test/`. `test/ui/fakedom.mjs` is a tiny DOM stand-in for
screen tests. `test/game/machine.test.mjs` drives the whole game layer
through a fake transport: message -> view, action -> outgoing message,
phone-side timeouts, reconnect and rejoin.
