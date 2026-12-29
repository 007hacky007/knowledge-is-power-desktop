# Phone <-> game message flow

What a replacement phone (the web page) must send and handle, from the avatar step to the end of a game. Verified against the real game (CUSA09558 1.01 in shadPS4) with three bots (`run/kipbot`, driven by a scripted answerer) unless marked "static" (read from the dumps or the decompiled prx only). Transport, framing and the join handshake are in `protocol.md`; they are not repeated here. All JSON goes on application transfer ID -7503. No game code is reproduced.

Conventions below: "G -> P" is game to phone, "P -> G" phone to game. `KIP.` stands for the `KnowledgeIsPower.` prefix of `TypeString`; the other classes use the bare name. Colours are Unity `Color` objects `{"r","g","b","a"}` with floats 0..1, except `Colour` in `PowerPlayPlayer` and `RejoiningClientOwnProfileMessage`, which is `Color32` (ints 0..255).

## 1. Lobby

### 1.1 Order that works

After the join handshake in `protocol.md` (InterfaceVersion, ClientRequestPlayerID, AssignPlayerIDAndSlot, empty ResourceRequirements, `ClientQuizCommandMessage{action:31}`, avatar status list):

1. P -> G `DeviceInfoMessage{"Response":10,"DeviceSize":2,"DeviceOS":1,"DeviceModel":"Web","DeviceType":"Handheld","DeviceUID":"...","DeviceOperatingSystem":"Web","DeviceName":"Bot0"}` (eDeviceSize 1..3, eDeviceOS 1 Android, 2 iOS, ...). Sent in every successful run; the lobby also completed in a run where it came late, so it does not gate the start. The game uses it for telemetry.
2. P -> G `KIP.ClientRequestAvatarMessage`, G -> P `KIP.ServerAvatarRequestResponseMessage`, P -> G `KIP.ClientConfirmAvatarMessage` (as in `protocol.md`). Every phone also gets `KIP.ServerAvatarStatusMessage{AvatarID, Available:false}` when someone takes an avatar.
3. P -> G portrait upload (1.2).
4. P -> G `ClientPlayerProfileMessage`. All four strings must be non-empty (1.3).
5. Once every connected player has a valid profile and there are at least 2 players, every phone gets `ClientQuizCommandMessage{action:14}` (StartGameButtonPrompt).
6. Any phone sends `StartGameButtonPressedResponseMessage{"Response":9}` and the game starts at once (1.4).

Observed (bot timings, about 6 s from join to start):

```
P->G {"TypeString":"ClientPlayerProfileMessage","playerName":"Bot0","uppercasePlayerName":"BOT0","deviceCultureName":"en-GB","playerCardId":"CARD_1"}
G->P {"TypeString":"ClientQuizCommandMessage","action":14,"time":0.0}
P->G {"TypeString":"StartGameButtonPressedResponseMessage","Response":9}
```

### 1.2 Portrait photo

- Message: a 2-segment batch, exactly as in That's You (that project's protocol notes, section 1.7): segment 1 is the JSON header on ID -7503, segment 2 the raw JPEG on ID = `TransferID`; the outer network message ID is `TransferID + 1`.
- Header: `{"TypeString":"ClientImageResourceContentTransferMessage","TransferID":100,"ImageGUID":"<new lowercase GUID>","ImgType":2}`. ImgType 2 is PlayerPortrait (enum: 0 Unspecified, 2 PlayerPortrait). The phone invents the GUID; the game keys the portrait by it from then on.
- There is no reply to the upload itself. The game forwards the bytes unchanged to the other phones (1.6) and uses them on the TV scoreboard (confirmed by screenshot: a 512x512 baseline JPEG, quality 80, about 40 KB, shown in the round player frame).
- Big transfer is not needed for portraits. From the shipped `NetworkConfig` constants: big transfer is only used above `BigTransferThresholdBytes` = 131062 bytes, up to `BigTransferMaxSizeBytes` = 262144, split into 65526-byte chunks (`BigTransferSplitSize`). `MaxContentSendSizeBytes` is 262134. Keep portraits well under 128 KB (the original app's batch buffer was 64 KB anyway) and the normal part transfer is enough. Big transfer format (static, not exercised): the payload starts with the 8-byte magic, then int32 data size, then int32 transfer ID, then the data, sent as consecutive normal transfers of at most the split size.
- The portrait is optional for starting (the start prompt came before the portraits were sent in one run), but without it the player has an empty frame and `ImageGUID` all zeros in power-play lists.

### 1.3 Profile validity

`ClientPlayerProfileMessage` is silently dropped unless `playerName`, `uppercasePlayerName`, `deviceCultureName` and `playerCardId` are all non-empty. With an empty `playerCardId` the lobby never completes (no start prompt). The original app's card values are unknown; any non-empty string works (`"CARD_1"` was used). The name shows on the TV and in `PlayerNameQuizStateMessage` to the others.

### 1.4 Starting and who is host

- There is no host. The game sends action 14 to every connected phone and accepts `StartGameButtonPressedResponseMessage` from any of them. The "hold to start" animation is purely phone-side (`StartGameButtonSetIsBeingHeldRequest` / `UpdateProportionRequest` in the app); the page should send the message when the hold completes.
- The lobby waits (static, `FrontEndSequence`) until: every client has a non-empty player name, at least 2 clients, and (online only) every peer server has a client. Then it sends action 14 once to all active phones. If the conditions break before Start is pressed, it goes back to waiting.
- On Start every phone gets, in this order: `ClientGameIDMessage{GameID}`, `ClientHoldingScreenCommandMessage` type 4 (LOOK_AT_TV), `PlayerJoinedMessage{CurrentPlayerID, OldPlayerID, SlotID}` plus `PlayerNameQuizStateMessage{PlayerName, PlayerID}` for every other player, `KIP.ServerColourMessage` (RoundType -1), then the other players' portraits (1.6). Slots were not renumbered in our runs (they already were 0..2).

### 1.5 ClientQuizCommandMessage actions

Game -> phone command; `time` is always 0.0. Values (NetworkLibrary.eAction): -1 NotSet, 1 Idle, 4 ContinueButton, 5 HoldingScreen, 14 StartGameButtonPrompt, 15 EndOfGameMessage, 29 Pause, 30 Unpause, 31 EditProfile, 32 EndOfGameFact.

| action | Seen | Meaning for the page | Reply |
|---|---|---|---|
| 31 EditProfile | right after join | start the profile flow (avatar, photo, name) | avatar messages, portrait, profile |
| 1 Idle | static: sent to named lobby players when the lobby (re)enters its waiting state | idle/waiting screen | none |
| 14 StartGameButtonPrompt | lobby complete | show hold-to-start | `StartGameButtonPressedResponseMessage{Response:9}` |
| 5 HoldingScreen | constantly, always as the subclass `ClientHoldingScreenCommandMessage` | holding screen by `HoldingScreenType` | none |
| 4 ContinueButton | after the answer reveal of each question | Continue button | `ContinuePressedResponseMessage{"Response":3}` |
| 15 EndOfGameMessage | end of game (see 2.8) | end session screen | none |
| 32 EndOfGameFact | as `ClientEndOfGameFactCommandMessage{FactNumber}` (see 2.8) | show fact N | none |
| 29 / 30 | Pause / Unpause when the TV pauses | pause overlay | none |

`ClientHoldingScreenCommandMessage` adds `HoldingScreenText` (empty in all observed cases), `HoldingScreenType`, `OtherPlayerIndex` (-1) and `ShowPortraitPhotoControls` (false). Types: 1 BLANK, 4 LOOK_AT_TV (the usual "look at the TV" screen between phases), 5 WAITING_FOR_NEW_JOINERS, 6 CUSTOM_MESSAGE (show the text), 8 REJOIN (sent to a phone that rejoins mid-question), 9 GET_READY (about 7 s before each answering phase). Observed: 4, 8, 9.

Continue: after each question the game sends action 4 to all; every phone answered within 2 s and the game moved on as soon as all had pressed (about 2 s later). What happens if a phone never presses was not tested; assume it waits like the other steps.

### 1.6 Resources (portraits of the others)

- G -> P `ImageResourceContentTransferMessage{TransferID, ImageGUID, Acknowledge:true}` + JPEG as a 2-segment batch (header and data segment both use `TransferID`). The game pushes every other player's portrait right after Start, and answers `RequestResourceMessage{"ResourceGUID":"..."}` with the same message.
- G -> P `ResourceRequirementsMessage{Requirements:[{GUID, Rqrmnt}]}`; Rqrmnt 1 Required, 2 SafeToUnload, 0 none. Before every round (and on each round's power-play phase) the game lists all players' portrait GUIDs, including the phone's own.
- P -> G reply: for each Required GUID the phone does not have, `RequestResourceMessage`; once it has them all, `AllResourcesReceivedMessage` echoing the list. The game blocks the round until every phone confirms and re-sends the requirements every 30 s (we let it wait 4 minutes; it never gave up). Our bots confirmed in 0.3 s. An empty list must be confirmed too (it is sent on join and after a rejoin).

```
G->P {"TypeString":"ResourceRequirementsMessage","Requirements":[{"GUID":"1796baf5-...","Rqrmnt":1},{"GUID":"6d0461e5-...","Rqrmnt":1},{"GUID":"495e21ae-...","Rqrmnt":1}]}
P->G {"TypeString":"RequestResourceMessage","ResourceGUID":"6d0461e5-..."}
G->P {"TypeString":"ImageResourceContentTransferMessage","TransferID":75,"ImageGUID":"6d0461e5-...","Acknowledge":true}  + 39590 bytes JPEG
P->G {"TypeString":"AllResourcesReceivedMessage","Requirements":[ ...same list... ]}
```

`Acknowledge:true` did not need an `AcknowledgeContentTransferMessage` reply; the game never waited for one.

## 2. Game

### 2.0 Shape of a game

Two games were played with 3 bots, each about 45 minutes of game time. Both reached the Finale and both ended with the emulator crashing (see 2.8). Observed sequence of game 1: Trivia x3, Linking x1, Trivia x3, Sorting x1, Trivia x3, Finale x3 (then crash). Game 2: Trivia x3, Linking x1, Trivia x3, Sorting x1, Trivia x3, Finale x3 (then crash). Every trivia question has its own category select and, from the second question on, a power play phase. Some trivia questions use `LST...en` IDs (multi-text trivia sets) but look exactly like `TRV` ones on the wire. Each round starts with `KIP.ServerColourMessage` carrying the round type and the theme tints. `Round.RoundType`: 1 Trivia, 2 Guesstimate, 3 Sorting, 4 Linking, 5 FinalRound, -1 none (lobby). Challenge rounds (3, 4) were sent with all-black tints, the Finale with all-black tints and `Rainbow:true`.

Per Trivia question:

1. Category select (2.1), unless it is a challenge round.
2. LOOK_AT_TV, ServerColour, LOOK_AT_TV.
3. Resource requirements (1.6).
4. Power plays (2.3), from the second question on.
5. GET_READY (type 9), then the answering phase (2.2).
6. LOOK_AT_TV while the TV reveals, then Continue (action 4), then LOOK_AT_TV.

The game waits for every connected phone at every phone step (category choice, power play choice, trivia answer, linking and sorting answers, Continue, resources). It does not run its own answer timer: a phone that never answers stalls the game (we waited 50 s on a trivia question with a 15 s duration, and over 3 minutes on a linking question). The phone must run the `QuestionDuration` countdown itself and submit when it expires. Disconnected players are not waited for (section 3).

### 2.1 Category select (with "power pick" override)

```
G->P {"TypeString":"KnowledgeIsPower.ServerCategorySelectChoices","CategoryChoices":[{"DisplayText":"Competitive Sports","Colour":{"r":1.0,"g":0.784,"b":0.471,"a":1.0},"DoorIndex":0,"ChoiceType":8}, ... 4 entries ...],"BackgroundTint":{...},"PrimaryTint":{...},"SecondaryTint":{...}}
   (about 25 s of TV presentation)
G->P {"TypeString":"KnowledgeIsPower.ServerRequestCategorySelectChoice"}
P->G {"TypeString":"KnowledgeIsPower.ClientCategorySelectChoice","ChosenCategoryIndex":3}
G->P {"TypeString":"KnowledgeIsPower.ServerBeginCategorySelectOverride","DurationSeconds":15.0,"InitialCategorySelectChoice":"The World Today","DoorIndex":6}
P->G (optional) {"TypeString":"KnowledgeIsPower.ClientCategorySelectOverride","DurationSeconds":3.0}
G->P {"TypeString":"KnowledgeIsPower.ServerStopCategorySelectOverride"}
G->P (to the overriding player only) {"TypeString":"KnowledgeIsPower.ServerCategorySelectOverrideSuccess","CategorySelectOverrideSuccess":true,"CategorySelectOverridePlayerName":"Bot1"}
P->G {"TypeString":"KnowledgeIsPower.ClientStopCategorySelectOverrideResponse","OverrideSent":true|false}
```

- Show the 4 `DisplayText`s from `ServerCategorySelectChoices` as soon as it arrives; enable picking on `ServerRequestCategorySelectChoice`. `ChosenCategoryIndex` is the 0-based index into `CategoryChoices` (not `DoorIndex`). `ChoiceType` is `QuestionManager.CategorySelectType` (1 Meta, 3 Tier3or4, 5 Own, 7 Mystery "Lucky Dip", 8 Tier2, 9 FollowOn, ...); `Colour` is the tile colour.
- The choice phase ends when all phones have chosen.
- Override ("power pick", TV text `Veto_Status` "{0} has used a POWER PICK"): `ServerBeginCategorySelectOverride` tells the phone which category won (`InitialCategorySelectChoice`, `DoorIndex`) and opens a `DurationSeconds` window in which the player can force their own pick. `ClientCategorySelectOverride.DurationSeconds` is how long the player held (value semantics not verified; 3.0 was accepted). The first override ends the window at once and the overrider gets `ServerCategorySelectOverrideSuccess`. Without an override the window ran its 11 to 15 s.
- `InitialCategorySelectChoice` is not always the same for all phones: sometimes every phone got the winning category, sometimes a phone got its own pick (for example bot0 "Performing Arts" and bot2 "70s Music" in the same window). Treat it as "the category this phone is shown as selected" and display it as such. Players who have already used their power pick do not get `ServerBeginCategorySelectOverride` again (the app text says "Play a Power Pick once per game"); they still get `ServerStopCategorySelectOverride` and must answer it.
- After `ServerStopCategorySelectOverride` every phone answers `ClientStopCategorySelectOverrideResponse{OverrideSent}`: true if it sent an override in this window.

### 2.2 Trivia answering phase

```
G->P {"TypeString":"KnowledgeIsPower.ServerBeginTriviaAnsweringPhase","QuestionID":"TRV00345","QuestionText":"Which famous British bard was born in Stratford-upon-Avon in 1564?","QuestionDuration":15.0,
      "Answers":[{"DisplayIndex":0,"DisplayText":"Walt Disney","IsCorrect":false},{"DisplayIndex":1,"DisplayText":"Cacofonix","IsCorrect":false},{"DisplayIndex":2,"DisplayText":"William Shakespeare","IsCorrect":true},{"DisplayIndex":3,"DisplayText":"Benjamin Button","IsCorrect":false}],
      "PowerPlays":[{"PowerType":5,"Count":1,"Culprits":[0]},{"PowerType":4,"Count":1,"Culprits":[2]}],
      "PowerPlayPlayers":[{"SlotIndex":0,"Name":"Bot2","ImageGUID":"1796baf5-...","Colour":{"r":255,"g":255,"b":255,"a":255},"Self":false,"Away":false}, ...],
      "RoundType":1,"BackgroundTint":{...},"PrimaryTint":{...},"SecondaryTint":{...}}
P->G {"TypeString":"KnowledgeIsPower.ClientTriviaAnswer","ChosenAnswerDisplayIndex":2,"AnswerTime":2.0,"NumBombsExploded":0,"PaintCleared":false,"IceCleared":false,"NumWrongAnswers":0,
      "TotalPaintLayersPerAnswer":0,"PaintLayersClearedAnswer0":0,"PaintLayersClearedAnswer1":0,"PaintLayersClearedAnswer2":0,"PaintLayersClearedAnswer3":0,
      "TotalIceLayersPerAnswer":0,"IceLayersClearedAnswer0":0,"IceLayersClearedAnswer1":0,"IceLayersClearedAnswer2":0,"IceLayersClearedAnswer3":0}
G->P (after the last phone answered, 0.4 s) ClientHoldingScreenCommandMessage type 4
```

- Display the question text and the 4 answers in `DisplayIndex` order. `IsCorrect` is sent to the phone (the page must not reveal it). Picture questions ("What sauce can you see in this picture?") show the picture on the TV only; nothing image-related is sent to the phone.
- `ChosenAnswerDisplayIndex`: the `DisplayIndex` picked. `AnswerTime`: seconds from the start of the phase to the answer; it drives the score (2.0 s scored 300 for a correct answer on a 15 s question). When the timer expires with no answer, send `ChosenAnswerDisplayIndex:-1` and `AnswerTime` = `QuestionDuration`; the game accepted that and moved on.
- `PowerPlays` is the list of effects hitting this phone this question (empty if none): `PowerType` (see 2.3), `Count` (how many, e.g. bombs), `Culprits` (slot indices of the attackers; look them up in `PowerPlayPlayers` for name and portrait). `PowerPlayPlayers` lists all players with `Self` marking the receiving phone and `Away` for disconnected ones. `Colour` was always white (no colours are assigned in this game; `ServerAssignColourMessage` exists only in the app).
- Effect stats (static, `KIPPlayerManager.SetTimedAnswer`): the game stores `NumBombsExploded`, `PaintCleared`, `IceCleared`, `NumWrongAnswers` and the per-answer paint and ice layer counts on the player; they feed commentary and telemetry, not the score as far as seen. Send realistic values: bombs the player tapped, whether the paint (gloop) or ice was cleared, wrong taps, and how many layers per answer were cleared.
- What each effect looks like on the phone (from the app's English UI table, see section 4): Freeze (4) "Encase answers in ice" (tap the ice away), Bomb (5) "BOMBLES, Throw bombs over answers" (hint "Avoid the Bombles"; tapping one explodes it), Paint (7) "GLOOP, Cover answers in gloop" (hint "Wipe to clear gloop"), Mask (9) "NIBBLERS, Remove letters from answers", and the "DOUBLE TROUBLE" combinations Gloop_Freeze (10), Freeze_Bomb (11), Gloop_Nibblers (12). Bet (1) "Guess who will answer correctly" and the points multiplier ("POINTS PARTY", "Points multiplier for all"; type 6 Overload or 8 Flashpoints, not settled) only change scoring. The game sends only type and count; the phone invents the obstacle layout and reports the stats above.

### 2.3 Power play choice

```
G->P {"TypeString":"KnowledgeIsPower.ServerBeginPowerPlayPhase","PowerPlays":[{"DisplayIndex":0,"PowerType":4,"PowerTarget":2,"PowerPlayTargets":[0,1],"New":false,"TargetCount":1},{"DisplayIndex":1,"PowerType":5,"PowerTarget":2,"PowerPlayTargets":[0,1],"New":false,"TargetCount":1},{"DisplayIndex":2,"PowerType":7,"PowerTarget":2,"PowerPlayTargets":[0,1],"New":false,"TargetCount":1}],
      "PowerPlayPlayers":[...as in 2.2...],"RoundType":1}
   (about 25 s of TV presentation)
G->P {"TypeString":"KnowledgeIsPower.ServerRequestPowerPlayChoice"}
P->G {"TypeString":"KnowledgeIsPower.ClientPowerPlayChoice","PowerPlaySlotIndex":0,"TargetSlotIndex":[1]}
```

- Each phone gets its own list of three slots. An empty slot has `PowerType:-1`, `PowerTarget:-1`, `TargetCount:-1` and no targets; do not offer it. `New` marks a power play unlocked this round.
- `PowerType` (PowerPlay.PowerType): 1 Bet, 2 Duel, 3 Buddyup, 4 Freeze, 5 Bomb, 6 Overload, 7 Paint, 8 Flashpoints, 9 Mask, 10 Gloop_Freeze, 11 Freeze_Bomb, 12 Gloop_Nibblers. Offered in our games: 1, 4, 5, 6, 7, 10, 11, 12; received as effects: 1, 4, 5, 6, 7, 8.
- `PowerTarget`: 1 Self, 2 Others, 3 Any, 4 All, 5 AllOthers, 6 AnyOthers, 7 MultipleOthers. `PowerPlayTargets` are the slot indices the player may pick, `TargetCount` how many to pick.
- Reply: `PowerPlaySlotIndex` = the chosen entry's `DisplayIndex`; `TargetSlotIndex` = list of chosen slot indices (the game maps them through the slot table).
- The phase ends when every phone has replied. Not tested: what the app sends when the player picks nothing in time (a reasonable guess is the first non-empty slot with the first allowed target, or an empty target list).

### 2.4 Linking

```
G->P {"TypeString":"KnowledgeIsPower.ServerBeginLinkingAnsweringPhase","QuestionID":"LSL00054en","QuestionText":"Link the number to the song title","QuestionDuration":35.0,
      "LinkingAnswers":[{"DisplayText":"Ninety Nine","AnswerID":"LSL00054_AnswerA01","MatchIndex":1,"Direction":1},{"DisplayText":"_____ Red Balloons","AnswerID":"LSL00054_AnswerB01","MatchIndex":0,"Direction":2}, ... 30 entries ...]}
P->G (while playing, per link) {"TypeString":"KnowledgeIsPower.ClientChallengeIntermediateAnswer","Correct":true}
P->G (when done or when the timer ends) {"TypeString":"KnowledgeIsPower.ClientLinkingAnswer","ClientLinkingCorrectAnswerCount":15,"ClientAnswers":[{"FromID":"LSL00054_AnswerA01","ToID":"LSL00054_AnswerB01","Correct":true}, ...]}
```

- `LinkingAnswers` mixes both columns in one list. `Direction` (QuestionManager.ChallengeDirection) tells the side: 1 Up / 2 Down were seen, i.e. "A" items 1 and "B" items 2 (the other values 4 Left, 8 Right and the diagonals exist in the enum). `MatchIndex` is the list index of the correct partner (the pairs point at each other).
- The game never sends `ServerRequestLinkingAnswer` (no code creates it), so the phone must submit on its own: when all pairs are linked, or when its `QuestionDuration` countdown ends. The game waits until every phone has submitted.
- `ClientAnswers`: one entry per link the player made, `FromID` / `ToID` the two `AnswerID`s and `Correct` whether they match. `ClientLinkingCorrectAnswerCount`: number of correct links (the score input; static, `SetFuzzyChallengeAnswer`).
- `ClientChallengeIntermediateAnswer{Correct}` is sent per link as it is made (static: `SetFuzzyChallengeAnswer` stores it per player). Our sends were accepted; their visible effect on the TV was not observed.

### 2.5 Sorting

```
G->P {"TypeString":"KnowledgeIsPower.ServerBeginSortingAnsweringPhase","QuestionID":"SRT00001","QuestionText":"Bill Murray or Robin Williams?","LeftBucketLabel":"Bill Murray","LeftBucketID":"SRT00001_Group1","RightBucketLabel":"Robin Williams","RightBucketID":"SRT00001_Group2","QuestionDuration":35.0,
      "SortingAnswers":[{"DisplayText":"Ghostbusters","AnswerID":"SRT00001_Answer101","AnswerDirection":1},{"DisplayText":"Good Will Hunting","AnswerID":"SRT00001_Answer201","AnswerDirection":2}, ... 25 items ...]}
P->G per item {"TypeString":"KnowledgeIsPower.ClientChallengeIntermediateAnswer","Correct":false}
P->G {"TypeString":"KnowledgeIsPower.ClientSortingAnswer","ClientSortingCorrectAnswerCount":14,"SortingAnswers":[{"AnswerID":"SRT00001_Answer101","AnswerBucketID":"SRT00001_Group1","Correct":true},{"AnswerID":"SRT00001_Answer105","AnswerBucketID":"SRT00001_Group2","Correct":false}, ...]}
G->P (0.4 s after the last phone) ClientHoldingScreenCommandMessage type 4
```

- Items are swiped one at a time into the left or right bucket. `AnswerDirection` 1 = left bucket, 2 = right bucket (QuestionManager.SortingDirection).
- Like Linking, `ServerRequestSortingAnswer` is never sent; the phone submits when all items are sorted or the countdown ends, listing the items it sorted (`AnswerBucketID` is the bucket chosen, `Correct` whether it matches). `ClientSortingCorrectAnswerCount` is the number correct.

### 2.6 Guesstimate (static only)

Not seen in two games. The game text table has only 6 guesstimate questions (`GSS00001`..`GSS00006`, against about 4700 trivia and 1500 each of the other kinds), so the round looks cut or very rare. Messages, from the dump:

- G -> P `KIP.ServerBeginGuesstimateAnsweringPhase{QuestionID, QuestionText, QuestionDuration, MinimumValue, MaximumValue, CorrectValue, Interval, Unit, GUQData, ResourceMap:[{Name, GUID}]}`. The question data gives min, max, interval and unit (for example 5..30 step 1 "centimetres"); the phone shows a slider over that range. `GUQData` and `ResourceMap` are unexplained; `ResourceMap` names image resources by GUID, which would arrive through the normal resource path (1.6).
- G -> P `KIP.ServerRequestGuesstimateAnswer{}`: unlike Sorting and Linking, the game does create this one, so it probably asks for the answer when its own timer ends.
- P -> G `KIP.ClientGuesstimateAnswer{"ClientGuesstimateAnswerValue": 28.0}`: the slider value (float), sent once, at the latest on request. Whether an early answer (before the request) is accepted is not verified.

### 2.7 Final round

- Starts with `ServerColourMessage{RoundType:5, Rainbow:true}` and all-black tints, about 50 s of TV intro, then the usual resource requirements.
- Each finale question: `ServerBeginPowerPlayPhase` with a single power play (`RoundType:5`; seen Paint for "Others" with `TargetCount:1`, and Bomb with `PowerTarget:5` AllOthers and `TargetCount:2`, where the phone sends all targets), `ServerRequestPowerPlayChoice`, GET_READY, then `ServerBeginTriviaAnsweringPhase` with a `FNL...` question and `RoundType:5`, answered exactly like trivia. There is no category select and no Continue between finale questions; the next power play phase follows about 7 s after the reveal.
- One finale question about 60 s end to end.

### 2.8 End of game (static only)

Not reached live: in both games the emulator crashed in `UnityGfxDeviceWorker` (access violation at the same guest address) about 8 s after the third finale question was answered, i.e. at the start of the win sequence. From the decompiled `WinSequenceFlow.PresentFactScroll` and the handlers:

- The winner gets the "fact scroll". If the game does not yet know how many facts the phone has, it sends `KIP.ServerRequestEndOfGameFactCount{}` to that phone and waits (until the answer arrives or the player goes missing).
- P -> G `KIP.ClientEndOfGameFactCount{"FactCount":70}`: the number of facts the phone knows. The original app has 70 (`KFC00001`..`KFC00070`, section 4).
- The game then advances its saved fact index (`GameData.EndOfGameFactIndex`, kept in the save file, wrapping back to 1 when it reaches the count) and sends the winner `ClientEndOfGameFactCommandMessage{"action":32,"time":0.0,"FactNumber":n}`. The phone shows fact n (the app UI: "Tap to open", then "Tap to continue"); no reply is defined. Whether n is 1-based (likely, given the wrap to 1) is not verified.
- `ClientQuizCommandMessage{action:15}` (EndOfGameMessage) is sent to all phones by `TargetClientState.SetClientStateEndOfGame` when the game is quit or ends; the phone goes back to its "connected, waiting" screen. On return to the front end, That's You re-sends EditProfile to everyone; KiP has the same `SendRestartProfileMessagesToConfirmed`, so expect `action:31` again for the next game (not verified).

### 2.9 Timing summary (observed)

| Step | Gap |
|---|---|
| CategorySelectChoices -> RequestCategorySelectChoice | 24 to 26 s |
| last choice -> BeginCategorySelectOverride | 0.3 s |
| override window | 15 s, or until the first override |
| BeginPowerPlayPhase -> RequestPowerPlayChoice | 24 to 25 s |
| last power play choice -> GET_READY | 30 to 45 s (TV animation of the effects) |
| GET_READY -> BeginTriviaAnsweringPhase | 7 s |
| last answer -> LOOK_AT_TV | 0.4 s |
| LOOK_AT_TV -> Continue (action 4) | 20 to 26 s |

## 3. Disconnect, rejoin, leave

- Silent drop in game (bot process killed, no message): after the 17 s death timer (`ConnectionDeathTimeSec` = 17.0, warning at 7.0, heartbeat 1.0 s) the player stays in the game (presumably shown as away; `PowerPlayPlayers` has an `Away` flag, not observed set); the others got no `PlayerLeftMessage`. The next category select went on with the two remaining phones; the dropped player, which had rejoined by then but was still on the REJOIN screen, was not asked and not waited for.
- Rejoin with the same UID 28 s after the drop: normal join handshake, then `AssignPlayerIDAndSlotMessage` with the same PlayerID and SlotID and `DisplayName` = the profile name, an empty `ResourceRequirementsMessage`, `ClientHoldingScreenCommandMessage` type 8 (REJOIN), and `PlayerJoinedMessage` + `PlayerNameQuizStateMessage` for every other player. No EditProfile: the profile is kept. At the next catch-up point (the end of that category select, 29 s later) it got LOOK_AT_TV, `RejoiningClientOwnProfileMessage{"Name":"Bot2","PortraitGUID":"1796baf5-...","Colour":{"r":255,"g":255,"b":255,"a":255},"AvatarID":"SPACEMAN"}`, `ClientGameIDMessage` (same ID), `ServerColourMessage`, and the resource requirements for the round; it requested all three portraits (the game sent its own back too) and played on normally.
- A page that reloads must therefore keep the UID (and ideally the portrait) in local storage and rejoin with the same UID; the game restores name, avatar and portrait GUID.
- `ClientDisconnectMessage{}` (the app's "leave" confirm), tested in the lobby with a 4th bot after it had a full profile: the player was removed at once (0.4 s later the others got action 14 again and the TV showed "Three players connected"), its avatar was freed (`ServerAvatarStatusMessage{"AvatarID":"MAGICIAN","Available":true}` to the others). No `PlayerLeftMessage` in the lobby (players are only announced to each other at Start). The leaving phone got nothing back. In game it was not tested; the handler is the same one the death timer uses (`ClientJoinRequestManager.HandleClientDisconnectMessage`), so it should behave like the silent drop above without the 17 s wait.
- Lobby drop without the message: the player is removed after the 17 s death timer (static, same path).

## 4. Things the page must display

- Texts: everything game-specific arrives as ready-localised strings in the messages (question, answers, category names, bucket labels, link items, player names). The game picks the language itself (English in our runs; `deviceCultureName` did not change it). Phone UI strings are the app's own: its localisation tables are TSV text assets inside `extracted/apk/assets/bin/Data/` (English: `02284676ac6183942892f19594261deb`, 1364 lines; one file per language, for example Czech `0874d0f23896dbc4ab9ae346c4556ac9`). Useful keys: `LookAtTvInstruction` "Look at the TV", `GetReadyInstruction` "Get Ready...", `WaitForOtherPlayersInstruction`, `WaitForNextQuestionInstruction` (rejoin), `CategorySelectInstructionLabel`, `OverruleButtonLabel` "POWER PICK" and the `Overrule*` labels, `PowerPlaySelect*`, `PowerPlayName_*` / `PowerPlayDescription_*`, `BombHintMessage`, `TutorialHintPaint/Linking/Sorting`, `LinkingAndSortingCounterLabel` "{0} to go", `PartyContinueStartButtonLabel` "START", `PartyContinueButtonLabel` "CONTINUE", `PartyGameFactClosedInstruction` / `OpenInstruction`.
- End-of-game facts: the 70 fact texts are in the same table, keys `KFC00001`..`KFC00070` (2.8).
- Images: only portraits (own and others', via 1.6). Question pictures ("What sauce can you see in this picture?") stay on the TV; no question image was ever sent to a phone. Guesstimate's `ResourceMap` is the only message that could reference other images (2.6).
- Audio: `ClientAudioClipContentTransferMessage` is phone -> game (Opus, `AudioCodec` 1) and is handled by the game, but the shipped app never sends it (no recorder in the app). Nothing to do.
- Colours: `KIP.ServerColourMessage{BackgroundTint, PrimaryTint, SecondaryTint, Rainbow, RoundType}` at Start and at each round start; the same three tints are repeated in `ServerCategorySelectChoices` and `ServerBeginTriviaAnsweringPhase`. Use them to theme the page (the app uses them for the sunburst background and buttons). Seen values: lobby beige (0.75, 0.69, 0.59), trivia purple (0.81, 0.51, 0.83) and pink (1.0, 0.56, 0.62), challenge rounds all black (keep the previous theme). `Rainbow` was false except in the Finale (true, with black tints).

## 5. Open questions

- End of game: the win sequence crashed the emulator twice at the same point, so `ServerRequestEndOfGameFactCount`, `ClientEndOfGameFactCommandMessage` (FactNumber base) and action 15 are from static analysis only. Also unknown: whether the game offers "play again" via the phones (action 14 again) or only from the controller.
- Guesstimate never appeared (6 questions in the text table). Semantics of `GUQData` and `ResourceMap`, and whether `ClientGuesstimateAnswer` may be sent before `ServerRequestGuesstimateAnswer`.
- What the original app sends on timeouts: trivia with no pick (`-1` was accepted, effect on score not checked), power play with no pick, partial linking/sorting lists. The game itself never times these out, so the page's own countdown is mandatory.
- `ClientCategorySelectOverride.DurationSeconds` meaning (hold time?) and why `InitialCategorySelectChoice` is sometimes per player.
- `ClientChallengeIntermediateAnswer`: accepted, but its effect on the TV counter or score was not observed.
- Which of PowerType 6 (Overload) and 8 (Flashpoints) is the app's "POINTS PARTY"; both were received as effects. Phone-side visuals of 6, 8 and 1 (Bet) as effects.
- Meaning of the trivia effect statistics (`NumBombsExploded`, paint and ice layer counters): stored by the game, consumer not traced (commentary or telemetry).
- `playerCardId`: any non-empty string works; the original values are unknown.
- In-game `ClientDisconnectMessage` and a rejoin after it (same UID) were not tested; only the silent drop and rejoin were.
- `ServerAssignColourMessage` exists in the app but the game never sends it; player `Colour` was always white. Whether the page should derive per-player colours itself is a design choice.
- Behaviour with 4 to 6 players and with 2 players was not exercised in a full game (3 players only; a 4th joined and left in the lobby).
- The emulator also crashed once right after the first category select in an earlier attempt; unrelated to the protocol but worth knowing for testing.

## 6. Test setup used

- 3 bots (`run/kipbot`, ports 19100..19102) driven by a Python script that answers every request after 1 to 5 s; bot0 always picks the correct answer. Logs and the handler script are in the session scratchpad, not in the repo.
- `kipbot` change (`native/kipnet/cmd/kipbot/main.go`): a stdin line with a `"_file"` key is sent as content (2-segment batch, header with the remaining fields, data = the file, outer ID = `TransferID` + 1), and a new `-savedir` flag stores received content blobs to files.

