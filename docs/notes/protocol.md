# Game <-> phone protocol

How "Knowledge is Power" (PS4, CUSA09558 1.01) talks to its phone app (`com.playstation.knowledge` 1.5), as far as confirmed against the real game running in shadPS4. The game uses Wish Studios's Wish.Core reliable UDP layer, the same code base as That's You! (see that project's `docs/notes/protocol.md` for the full behaviour of the layer). Only the differences and the confirmed facts are listed here. No game code is reproduced.

All integers are little-endian.

## Transport

- Plain UDP over IPv4. The game binds 9066..9071 (receive, one per port offset) and sends from one ephemeral socket to `phone:9060 + offset`. Phones use offset 0. The game tells phones apart by source IPv4 address only.
- Magic values (from `ProjectNetworkHelpers.KIPHelpers` and the Wish.Core static constructors; array data read from the metadata):

| What | Bytes | That's You! |
|---|---|---|
| Join request | `0C 89 E8 84 61 03 F4` + nonce(1) + uidLen(int32) + UID | different magic |
| Join response | `4E DD 96 66 3B 27 4F` + echoed nonce | different magic |
| Join refuse | `E5 58 FC 89 5C 8D F0` + reason | different magic |
| Data part | `AE 7F` + transferID, numParts, partIdx, partSize, partOffset (int32 each), payload | `79 22` |
| Ack | `8A 33` + transferID + 4 x uint64 missing masks (38 bytes) | same |
| Network message | `33 29` + appTransferID(int32) + length(int32) + payload | `31 54` |
| Batch | `84 12 40 EE` ... `32 90` | same |
| Big transfer | `FA 73 6E DF B5 3B CF E4` (not yet analysed; new in this game) | absent |

- JSON messages use application transfer ID -7503, payload `{"TypeString":"<class>",...}`. Classes in the `KnowledgeIsPower` namespace carry it in `TypeString` (for example `KnowledgeIsPower.ClientRequestAvatarMessage`); the rest use the bare name.
- Part payloads are at most 1002 bytes. Heartbeat: the game sends an ack with ID -1 and zero masks about every second.

## Confirmed join sequence

1. Phone: join request. Game: join response, an ID -1 ack, then `InterfaceVersionMessage` (`"KIP_2016-11-14-1222"`) and `SessionStateMessage` (`SessionID`).
2. Phone: `InterfaceVersionMessage` (echo), `ClientRequestPlayerIDMessage` (`UID`). Game: `AssignPlayerIDAndSlotMessage` (`PlayerID`, `SlotID`, `UDPPortOffset`, `DisplayName` "Player 1", `PSNID`), `ResourceRequirementsMessage`, `ClientQuizCommandMessage` (`action` 31), and one `KnowledgeIsPower.ServerAvatarStatusMessage` per avatar (COWGIRL, GOFF, HOTDOGMAN, LOVER, MOUNTAINEER, SCIENTIST, SPACEMAN, MAGICIAN).
3. Phone: `ClientPlayerProfileMessage` (`playerName`, `uppercasePlayerName`, `deviceCultureName`, `playerCardId`).
4. Phone: `KnowledgeIsPower.ClientRequestAvatarMessage` (`RequestID` GUID, `AvatarID`, `Request` true). Game: `KnowledgeIsPower.ServerAvatarRequestResponseMessage` (`RequestID`, `AvatarID`, `Available`). Phone: `KnowledgeIsPower.ClientConfirmAvatarMessage`.

Message classes and fields for both sides are extracted from the dumps into `work/messages.json` (not committed).
