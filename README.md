<h1 align="center">Knowledge is Power on Mac and PC</h1>

<p align="center">
  <b>Play the PS4 quiz party game "Knowledge is Power" on a Mac or a Windows PC, with your phones as controllers again.</b><br>
  No app to install: every phone just opens a web page. Bring your own copy of the game.
</p>

<p align="center">
  <a href="#how-to-play">How to play</a>
  &nbsp;·&nbsp;
  <a href="#getting-started">Getting started</a>
  &nbsp;·&nbsp;
  <a href="#what-you-need">What you need</a>
  &nbsp;·&nbsp;
  <a href="#questions">Questions</a>
  &nbsp;·&nbsp;
  <a href="#česky">Česky</a>
</p>

<p align="center">
  <img src="screenshots/title.jpg" width="820" alt="The pyramid of Knowledge is Power on the title screen">
</p>

> [!IMPORTANT]
> The game is not included. You need your own PS4 copy of Knowledge is Power (a backup of the game and
> its update). The scripts here turn it into a game that runs on your computer.

> [!WARNING]
> This is an early version. You build it from the command line, and there is no builder app yet. It is made
> for Macs with Apple silicon; the Windows game is experimental. Whole games have been played through, but mostly with two test players.

## What it is

Knowledge is Power (2017) is a PlayLink quiz for 2 to 6 players: pick a door to choose the topic, spoil the others' chances with ice, slime and bombs, answer fast, and climb the pyramid in the finale. It needed a phone app that has disappeared from the app stores, so the game could no longer be played.

This project brings it back:

- **The game runs natively** on Macs with Apple silicon, and on Windows PCs (experimental), without an emulator.
- **Phones need nothing installed.** Scan the QR code on the screen and the controller opens in the phone's browser. It looks like the original app, with the original art.
- **Selfies with the character masks**, as in the app: hats, beards, face paint, the hot dog suit and the space helmet. You can move, resize and turn the mask on the photo.
- **Plays on your home network.** The phones talk straight to the computer.
- **The languages of your copy**, voices included. The European release CUSA09558 with update 1.01 has English, Greek, Turkish, Czech and Hungarian.

| Pick a door | Answer the question |
| --- | --- |
| ![Two players choosing one of four doors](screenshots/doors.jpg) | ![A question with four answers](screenshots/question.jpg) |
| **Slime the others** | **Climb the pyramid** |
| ![The hot dog covered in slime](screenshots/power-play.jpg) | ![The pyramid of the final round](screenshots/pyramid.jpg) |

On the phones:

<p align="center">
  <img src="screenshots/phones.jpg" width="820" alt="The phone controller: join, character, category doors, power plays, linking and sorting rounds">
</p>

## How to play

1. Start the game on the computer that is connected to your TV (or just play on its screen) and pick a language.
2. Everybody scans the QR code in the top right corner with their phone camera, turns the phone sideways and taps **PLAY**.
3. Choose a character, take a selfie and enter your name. Then follow the TV.

The phones must be on the same Wi-Fi as the computer. A phone that drops out for a moment rejoins by itself.

The menus on the computer are controlled with the keyboard:

| Key | Does |
| --- | --- |
| Arrow keys | Move around the menus |
| Enter | Select (the PS4 Cross button) |
| Esc | Back (Circle) |
| H, P, K, L, Tab | Help, Play Online, the side buttons and Options, as shown on screen |
| J | Hide or show the QR code |

## Getting started

You build the game yourself from your own copy, in Terminal. The commands below are for a Mac; for a Windows PC see [Building](docs/DEVELOPERS.md#building) in the developer guide. A Mac can build the Windows game too.

1. **Get your game files.** A backup of your PS4 copy of Knowledge is Power and of its update 1.01, decrypted, as folders. Tested with the European release CUSA09558. `.pkg` files should work too but have not been tested.
2. **Get the phone app.** The Android app's APK file, version 1.5 (`com.playstation.knowledge`). The phones take their look, masks and translations from it. Without it they show a plain page in English.
3. **Install Unity Hub** from [unity.com/download](https://unity.com/download), sign in with a free Unity account, and install Unity 6000.6.10f1. The other tools are listed in the [developer guide](docs/DEVELOPERS.md#what-you-need).
4. **Download both repositories** into the same folder:

   ```sh
   git clone https://github.com/007hacky007/knowledge-is-power-desktop.git
   git clone https://github.com/007hacky007/knowledge-is-power-desktop-code.git
   cd knowledge-is-power-desktop
   ```

5. **Build it:**

   ```sh
   export KIP_BASE_DUMP=/path/to/CUSA09558
   export KIP_PATCH_DUMP=/path/to/CUSA09558-patch

   python3 -m pipeline.extract_app /path/to/app.apk
   python3 -m pipeline.build_web
   python3 -m pipeline.build_project --audio
   python3 -m pipeline.run_native --build-only --audio
   ```

6. **Play.** Open `KnowledgeIsPower.app` in `work/builds/mac`, or `KnowledgeIsPower.exe` in `work/builds/win`. Windows asks once whether the game may use the network: choose **Allow**, or the phones cannot join.

## What you need

| | |
| --- | --- |
| Computer | A Mac with Apple silicon (M1 or later), or a Windows 10/11 PC with a DirectX 11 graphics card (experimental) |
| Software | Unity 6000.6.10f1 with a free account, and the tools from the [developer guide](docs/DEVELOPERS.md#what-you-need) |
| Disk space | About 25 GB while building, besides Unity; about 4 GB for the finished game |
| Phones | A recent iPhone or Android phone with Safari or Chrome |
| Network | Phones and computer on the same Wi-Fi |

## Questions

**Is the game included?** No. There are no models, pictures, sounds, voices or questions here. The scripts read your own copy on your own computer.

**Why are there two repositories?** The PS4 game was compiled to machine code, so its scripts cannot be recovered automatically on your computer. They had to be translated from the machine code, and the result is derived from the game. It lives in [knowledge-is-power-desktop-code](https://github.com/007hacky007/knowledge-is-power-desktop-code), is not open source, and does nothing without your own copy of the game. Everything in this repository was written for this project or has its own open licence.

**How does the camera work?** Phones allow a live camera only on secure (https) pages, and the game's page on your Wi-Fi is not one. **CAMERA WITH MASK** therefore opens a small secure page on github.io, where you see yourself with the mask on. This needs internet. **OPEN CAMERA** uses the phone's own camera app and puts the mask on afterwards, without internet.

**Are my photos uploaded?** No. The two pages hand the photo over inside your phone's browser, and it then goes over your Wi-Fi to the computer that runs the game.

**Does it work on Windows?** The game builds, starts and plays with test phones in a virtual machine, and the picture looks like on the Mac. It has not been tried on a real PC with a graphics card yet, so treat it as experimental and tell us how it goes.

**Can I copy the finished game to another computer?** Yes, for yourself. Please do not upload it anywhere: it contains the original game.

**Is there more like this?** [That's You! on Mac and PC](https://github.com/007hacky007/thats-you-desktop) does the same for another PlayLink game, and it has a builder app.

## Česky

Knowledge is Power je kvízová party hra pro PS4 pro 2 až 6 hráčů, která se ovládá telefony. Původní aplikace pro telefony zmizela z obchodů, takže hra přestala jít hrát. Tento projekt ji vrací: hra běží přímo na Macu s Apple silicon (a zkušebně na Windows) a telefony nepotřebují žádnou aplikaci. Stačí naskenovat QR kód na obrazovce a ovladač se otevře v prohlížeči, včetně masek postav na selfie. Čeština i s dabingem je ve vydání CUSA09558 s aktualizací 1.01. Hra sama v repozitáři není: skripty ji sestaví z tvé vlastní zálohy. Zatím se sestavuje jen z příkazové řádky, postup je v části [Getting started](#getting-started).

## For developers

How the build works, all options, tests and the layout of the code: [docs/DEVELOPERS.md](docs/DEVELOPERS.md).

## Legal

This project is not affiliated with or endorsed by Sony Interactive Entertainment or Wish Studios. "Knowledge is Power" and PlayLink are their trademarks. The screenshots show the game running with this project. Use it only with a copy of the game that you own.

The [MIT licence](LICENSE) covers the code in this repository. Files under `native/rebuild/thirdparty` keep their own licence. It covers neither the game nor the translated code.
