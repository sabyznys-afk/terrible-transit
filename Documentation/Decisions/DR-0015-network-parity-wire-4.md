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
| `EventEnded` | client to host | my look | own cosmetics and emote | on change, else every 2 s | reliable |

`StationOperate` gains the commands PA, genre, rest, Hot-Seat and swap.

Every message is at most 256 bytes. A decoder takes a message whole or not at all: truncated, longer or implausible bytes change nothing. Older unreliable messages are dropped by sequence number. The host takes the sender's identity from the session, never from the message.

## Choices made by an agent (please check)
1. **Swaps need consent** outside a Hot-Seat window: pressing the key of a taken station asks its holder, who agrees by pressing their own station key within 15 s. During a Hot-Seat window the swap is immediate, as before. This also changes what the host's own key does when at least two are aboard (before: "taken").
2. **Any crew member may start a Hot-Seat** from the pause menu (before: only the host could, and its menu rarely offered it in a session).
3. **Cosmetics are believed, not proven.** Unlocks live in each player's own save, so the host only checks that an item exists and fits its slot. They change looks only.
4. The bus wears the host's decal and ornament for everybody.
5. A full bus does not fit one board message: the passengers the text board lists and then the most urgent are sent; the rest are left out of a client's board.

## Merge notes
A change that restricts message kinds or sizes per direction must allow `EventStarted` (host to client), `EventEnded` (client to host) and the `StationOperate` commands up to 8.

## Not done
- Road-event warnings and hits were already replicated. Director events still do not run in any network shift.
- A client's reward, save and campaign booking are not part of this change.
- Translations of the two new lines were written by the agent and not reviewed by a speaker.

## Evidence
Engine-free EditMode tests of the message formats and the swap rule, and a compile of all assemblies against Unity's reference DLLs. The game-side wiring (`CrewLink`, `DemoGameNet`, HUD, figures) has no executed test: it needs the PlayMode suite and a two-player session.
