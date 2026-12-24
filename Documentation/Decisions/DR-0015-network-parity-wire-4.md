# DR-0015: network clients see and do what the host does (wire format 4)

Date: 2026-12-24. Status: **IMPLEMENTED in a local branch, for the owner's review. Unity was not run; nothing was played.**

## Why
The owner asked for as much of the game as possible to be finished in code while away and allowed wire changes in the local branch. A network client did not get the level clock or result, breakdowns, the Needs Board and navigator list, or the station plates; its PA, genre and rest keys did nothing; it could not start a Hot-Seat or swap seats; nobody saw anybody else's cosmetics or emotes.

## Wire format 3 to 4
Builds of different formats refuse each other (`NetPlay.WireFormat`). The contracts package is not changed. Two gameplay kinds nobody used carry the new messages, one per direction, with a tag byte and a sequence number in front (`NetExtras`):

| Kind | Direction | Tag | Content | Rate | Channel |
|---|---|---|---|---|---|
| `EventStarted` | host to client | status | level, clock, limits, result, breakdowns, bus health, station readouts, Hot-Seat | 5 Hz | unreliable |
| | | board | unmet needs (whole rows), crew fatigue, next map nodes | 2 Hz | unreliable |
| | | looks | what each player wears and the last emote | on change, else 1 Hz | unreliable |
| | | notice | one player's line: button failed, swap asked, swap wanted, cooldown | on event | reliable |
| | | driver (A04) | to the remote driver only: input ack, how long it has been driven on, bus state, hold, power, steering pull, brake factor | 20 Hz | unreliable |
| | | hash, resync (A13) | level, leg, line, bus and a hash of the countable state; the same four again in front of a resend | 1 Hz; on request | unreliable; reliable |
| `EventEnded` | client to host | my look | own cosmetics and emote | on change, else every 2 s | reliable |
| | | ask resync (A13) | empty | on a lasting mismatch | reliable |

`StationOperate` gains the commands PA, genre, rest, Hot-Seat and swap. `PlayerInput` in a shift gains a 32-bit input number in front (the depot's use of the kind is unchanged).

Every message is at most 256 bytes. A decoder takes a message whole or not at all: truncated, longer or implausible bytes change nothing. Older unreliable messages are dropped by sequence number. The host takes the sender's identity from the session, never from the message.

## A04: the client driver predicts
The client at the wheel runs the same driving controller and input shaping on its own copy of the bus. Each ack puts that copy into the host's state and drives the steps the host has not had yet again (`DriverPredictor`). The difference to what was drawn fades out over about 0.15 s; more than 5 m is shown at once. Without an ack for 1 s the client goes back to drawing what it is sent, as before. The host stays authoritative: it takes inputs only, never a position. Collisions with the free-driving world are predicted from the client's own copy of the city; anything only the host decides (faults, doors, resets) arrives one round trip late.

## A13: desync detection and resync
Once a second the host sends where the shift is (level, leg, line, bus) and a hash of what changes in steps: who mans which station, delivered, fares, missed, left angry, who is where, crew and bags. The host hashes its view after putting it through its own encoders, so a cut passenger list does not count as a difference. A client asks for a resend after three checks in a row with the same difference (or on the wrong road), at most three times, then says so on screen. The host answers one request per player every 2 s: road first, then the whole view, reliably. The client forgets its message ordering and, on the wrong level, leg, line or bus, rebuilds the world. Not compared: positions, moods, wear, timers, cosmetics.

## A fix made on the way
A second shift in the same session left the first shift's `CrewLink` subscribed, so the host would have handled each request twice. `NetPlay.Begin` now disposes it. Found by reading; not reproduced in Unity.

## Choices made by an agent (please check)
1. **Swaps need consent** outside a Hot-Seat window: pressing the key of a taken station asks its holder, who agrees by pressing their own station key within 15 s. During a Hot-Seat window the swap is immediate, as before. This also changes what the host's own key does when at least two are aboard (before: "taken").
2. **Any crew member may start a Hot-Seat** from the pause menu (before: only the host could, and its menu rarely offered it in a session).
3. **Cosmetics are believed, not proven.** Unlocks live in each player's own save, so the host only checks that an item exists and fits its slot. They change looks only.
4. The bus wears the host's decal and ornament for everybody.
5. A full bus does not fit one board message: the passengers the text board lists and then the most urgent are sent; the rest are left out of a client's board.

## Merge notes
`PlayerInput` from a shift client is now 25 bytes. A change that restricts message kinds or sizes per direction must allow `EventStarted` (host to client), `EventEnded` (client to host) and the `StationOperate` commands up to 8.

## Not done
- Road-event warnings and hits were already replicated. Director events still do not run in any network shift.
- A client's reward, save and campaign booking are not part of this change.
- Translations of the two new lines were written by the agent and not reviewed by a speaker.

## Evidence
Engine-free EditMode tests of the message formats, the swap rule, the desync rule and the prediction (simulated 150 ms each way on a curved test road: the predicted bus stays within 0.3 m of where the host's bus is that much later; a simulation, not a measured link, and free driving is not in it), and a compile of all assemblies against Unity's reference DLLs. The game-side wiring (`CrewLink`, `DemoGameNet`, HUD, figures) has no executed test: it needs the PlayMode suite and a two-player session.
