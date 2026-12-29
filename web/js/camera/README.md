# Camera and selfie capture

`createMedia({ log })` in `media.js` gives the screens the camera, a selfie
renderer and the placeholder portrait.

Modules: `camera.js` (getUserMedia, flip, 10 s delayed release), `feeduv.js`
(square or 3:4 centred crop, mirroring for the front camera), `portrait.js`
(square 2D renderer and capture), `capture.js` (JPEG size rule, placeholder
portrait).

## The phone's camera app

Browsers give `getUserMedia` only to https pages, and the game serves this page
over plain http on the local network. The selfie screen then opens the phone's
own camera app through a file input (`capture="user"`), and
`media.photoPortrait(file)` crops the photo to the same square JPEG.

## Portrait rule

The game shows the portrait as a 512x512 JPEG in the round player frame on
the TV. `capture.js` encodes at quality 0.8 and steps down (0.65, 0.5, 0.35,
0.2) until the JPEG is under 64000 bytes, the original app's batch buffer.
Larger portraits are never sent (big transfers are not needed, see
`docs/notes/phone-flow.md` 1.2).

## Masks

The original app dressed the selfie as the chosen character: hat, hair,
glasses, face paint, colours. `pipeline/build_masks.py` takes these parts from
the player's own app; without the app the selfie stays plain.

- `mask-data.js` loads one character's files, `mask-renderer.js` draws them
  (WebGL2), `mask-fit.js` holds the maths, `mask.js` puts it together.
- `face-finder.js` runs MediaPipe's face landmarks on the phone. The code is
  downloaded by `pipeline.build_web` into `vendor/face/`, it is not in this
  repository.
- After the photo the mask can be dragged, resized, turned and taken off. A
  photo without a detected face starts with the mask in the middle.
- Not rebuilt: moving parts (snow, sparkles, wobble) and the stretched mouth.

## Live camera from a plain http page

`live.html` is a small page of its own for an https address (any static host).
`python3 -m pipeline.camera_page --out DIR` builds it, with nothing of the game
in it, and the public repository puts it on GitHub Pages. The selfie screen
offers the address in `LIVE_CAMERA` of `pipeline/build_web.py`, or the one given
with `--live-camera` (`""` = none). Finished games keep that address, so the
messages in `live-window.js` must stay compatible: the page opens in a new window, gets the mask from the game's
page by `postMessage` and sends the photo back the same way
(`live-window.js`). Nothing is uploaded. The camera page answers only a page from
a local network address (`isGamePage`), and starts the camera only then.
