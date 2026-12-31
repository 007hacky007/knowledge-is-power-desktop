# Developer guide

The game was a Unity 5.6 game compiled to machine code. This repository rebuilds it as a Unity 6 project on your computer, from three sources: the assets of your own copy, the C# code in the [code repository](https://github.com/007hacky007/knowledge-is-power-desktop-code), and the port's own code here.

## What you need

- A Mac with Apple silicon, or a Windows 10/11 PC (experimental). The Mac can build both games. About 25 GB of free disk space besides Unity.
- Your own backup of the game CUSA09558 (version 01.00) and of its update 01.01, decrypted. Folders or `.pkg` files both work. Other releases of the game are not tested.
- Unity 6000.6.10f1 with the build support of the system you build for, Mac or Windows (Mono; IL2CPP is not needed), and a licence activated in Unity Hub.
- Python 3.11 or newer with Pillow and, for `.pkg` files, `cryptography`; the .NET SDK 11, Go 1.27, Node.js 20 or newer for the tests.
- On a Mac also CMake and the Xcode command line tools, and for the Windows game mingw-w64 (`brew install mingw-w64`) or `zig`.
- On Windows also the mingw-w64 `gcc` on the `PATH`, for example from [WinLibs](https://winlibs.com). Put both repositories in a folder with a short path such as `C:\kip`.
- Optional: the Android app Knowledge is Power 1.5 (the APK). The phone page takes its art, fonts, sounds and texts from it. Without it the page works with a plain look and in English.

AssetRipper, Il2CppDumper, vgmstream, libogg, libvorbis and MediaPipe's face landmarks (for the selfie masks) are downloaded by the scripts in fixed versions and checked against the checksums in `pipeline/versions.json`.

## Building

Clone both repositories into the same folder, next to each other. Then, in this one:

```sh
export KIP_BASE_DUMP=/path/to/CUSA09558          # folder or .pkg
export KIP_PATCH_DUMP=/path/to/CUSA09558-patch   # folder or .pkg

python3 -m pipeline.extract_app /path/to/app.apk   # optional
python3 -m pipeline.build_web                      # the phone page
python3 -m pipeline.build_project --audio          # the Unity project
python3 -m pipeline.run_native --build-only --audio
```

On Windows write `python` instead of `python3`, and set the variables like this in PowerShell. `PYTHONUTF8` is needed, because the files hold Greek and Czech text:

```powershell
$env:PYTHONUTF8 = 1
$env:KIP_BASE_DUMP = "D:\CUSA09558"
$env:KIP_PATCH_DUMP = "D:\CUSA09558-patch"
```

Each computer builds its own game. A Mac also builds the Windows one:

```sh
python3 -m pipeline.run_native --target win --build-only --audio
```

The game is then in `work/builds/mac` or `work/builds/win`. Start `KnowledgeIsPower.app` or `KnowledgeIsPower.exe` and scan the QR code with phones on the same Wi-Fi. Everything the scripts write goes to `work/`, which git ignores.

| Variable | Default |
|---|---|
| `KIP_BASE_DUMP`, `KIP_PATCH_DUMP` | `~/Downloads/CUSA09558`, `~/Downloads/CUSA09558-patch` |
| `KIP_CODE_DIR` | `../knowledge-is-power-desktop-code` |
| `KIP_UNITY_EDITOR` | `/Applications/Unity/Hub/Editor/6000.6.10f1/Unity.app`, on Windows `C:\Program Files\Unity\Hub\Editor\6000.6.10f1` |
| `KIP_WORK_DIR` | `work` |
| `KIP_ASSETRIPPER` | downloaded |

## What the build does

1. `pipeline.merge` lays the update over the game.
2. `pipeline.dump_code` reads the class and field names from the game's binary with Il2CppDumper.
3. `pipeline.extract_game` exports scenes, models, textures and animations with AssetRipper.
4. `native/rebuild/skeleton/skeleton.py` makes an empty C# class for every class of the game, so that Unity can load all components.
5. `pipeline.scripts` puts real code over the empty classes: first `src/` of the code repository, then `native/rebuild/own`. A class that nobody wrote stays empty. `native/rebuild/own/drop.txt` lists the empty classes that are left out.
6. `pipeline.shaders` replaces the shader placeholders of the export: `shaders/` of the code repository, then `native/rebuild/own-shaders`. TextMesh Pro shaders come from the Unity editor.
7. `pipeline.audio` converts the Wwise sound banks to Ogg Vorbis and a description that the port's own sound engine plays.

After a change in the C# code, `python3 -m pipeline.build_project --sync-only` updates the project without exporting again.

## Layout

| Path | Contents |
|---|---|
| `web/` | the phone page, plain ES modules without a build step |
| `native/kipnet` | network library in Go: WebRTC server for the phones, page host; `cmd/kipwebbot` is a test phone |
| `native/rebuild/own` | C# written for the port: input, sound, saves, networking, and the replacements for commercial packages |
| `native/rebuild/own-shaders` | shaders written for the port |
| `native/rebuild/skeleton` | generator of the empty classes, and stand-ins for Unity 5.6 types that Unity 6 no longer has |
| `native/rebuild/thirdparty` | open source code with its own licence |
| `pipeline/` | the build scripts |
| `docs/notes` | the messages between the game and the phones |

## The camera page

Phones give a live camera only to https pages, and the game serves its page over plain http. The selfie with a live mask is therefore taken on a second small page, `web/live.html`, which `.github/workflows/camera-page.yml` publishes on GitHub Pages. The two pages talk directly in the browser: the mask goes one way, the photo the other, and neither is uploaded. To use your own copy, run `python3 -m pipeline.camera_page --out DIR`, put the folder on any https host and build the phone page with `--live-camera https://your.host/live.html`. With `--live-camera ""` the button is left out.

## Replacements for commercial packages

The game was made with packages from the Unity Asset Store. Their code must not get into either repository. If you add something that such a package did:

- Write it from the behaviour you see in the game and from the data in the scenes, not from decompiled package code.
- Cover only what this game uses. `native/rebuild/own/PlayMaker` runs the game's 99 state machines and nothing more.
- Keep class names and serialized field names, because the scenes refer to them.

## Tests

```sh
python3 -m unittest discover -s tests
node --test web/test
cd native/kipnet && go vet ./... && go test ./...
```

`python3 native/rebuild/skeleton/skeleton.py compile --translated` compiles all C# in a few seconds without starting Unity.

A game with test players, at three times the speed:

```sh
python3 -m http.server -d work/web-dist 8777 &
python3 -m pipeline.run_native --bots 2 --bot-delay 62 --seconds 1100 --seed 7 --name test --extra "-portKeys 5:cross,14:cross -portTimeScale 3"
```

Screenshots and an event log are written to `work/runs/native/test/shots`. `-portKeys` presses keys at the given seconds; here it picks the language and starts the game.
