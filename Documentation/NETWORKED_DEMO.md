# Networked demo (first version, 2026-12-11)

## Scope
One shift played by a host and up to seven clients on a local network, with the existing session layer (`SessionService`, A02) and the existing station classes. No new station system, no replicated physics frame.

## Acceptance criteria and state
| Criterion | State | Evidence |
|---|---|---|
| Host a shift, join by IP address, ready, start | done | `NetworkPlayModeTests`, `net_smoke.py` |
| Choose a station in the lobby; a taken one is refused; everybody starts where they chose | done | `MenuPlayModeTests` |
| A refused or unanswered join ends on an error screen and closes the socket | done | `MenuPlayModeTests` |
| Eight players, one per station; a taken station is refused | done | `net_smoke.py`, `NetworkPlayModeTests` |
| A client's station buttons and driving act on the host's shift | done | same |
| Clients see the same bus position, doors, passengers, music and crew list | done (bus within a few metres between processes) | same |
| A leaver's station goes back to automatic; clients return offline when the host quits | station: tested. Host loss: implemented, **not tested** | `NetworkPlayModeTests` |
| 10 % packet loss does not break the shift | done on loopback | `net_smoke.py --loss 0.10` |
| Two real computers | **not tested** | |
| Added delay and jitter (60 ms + up to 40 ms each way, 5 % loss) | the shift works on loopback; a number-key walk starts on screen after a median of about 0.23 s; walking by hand is predicted (`NetworkPlayModeTests`, 0.3 s round trip) | `net_smoke.py --loss 0.05 --delay 60 --jitter 40` (MEASURED, one PC) |
| Late join into a running shift; a dropped player comes back the same way | done | `SessionServiceTests`, `NetworkPlayModeTests` |
| A 3 s outage with all packets lost keeps the connection and loses nothing reliable | done | `UdpTransportTests` |
| Rejoin with the old identity after a lost link | works in automated tests: every client gets a one-use secret when it joins; after a drop the menu offers Rejoin for 5 minutes and the player returns with the same id, name and (if still free) station. Not tried with a real cable pull or on two computers. The secret is unencrypted like all traffic, is kept in memory only (closing the game forgets it), and does not survive a host restart | `SessionServiceTests` (50 drop and rejoin cycles), `NetworkPlayModeTests` |
| Host migration | **not implemented** | |

## How it works
- The host (and the offline game) runs the simulation and fills a `ShiftView`: everything a screen shows. `ShiftHud` and `PassengerCrowd` read only that, so host and client draw with the same code.
- `CrewLink`: the host sends the scalar part 20 times and the passenger list 10 times a second (unreliable; under 1000 bytes). Clients send station requests (reliable) and driving axes 30 times a second. The host validates; a client never changes the simulation.
- `UdpTransport` implements `ITransportAdapter`. It has no encryption and no NAT traversal: **development and LAN only**. Steam (A01) is still the shipping transport.
- `NetPlay` owns the socket and session. `MenuController` draws the screens over `MenuFlow` and `SessionMenuBridge`; `LobbyCrew` holds the station choices (host decides). Port 47700 (UDP). Windows may ask for a firewall permission when hosting.

## Joining a running shift
`SessionService` accepts a `Hello` in the lobby and while a shift runs; it then sends the shift start to that peer. The host adds the newcomer's body while the bus stands, or after 6 s if it does not stop (an empty driver's seat keeps the bus rolling). Until then the newcomer sees "You climb aboard at the next stop". A seat kept for a dropped player is given up when the session is full. Somebody who dropped has no body (found 2026-12-11: the host re-created it every frame).

## Known limitations
- A client who drives has no speed-limit and next-stop driver HUD, only the speed in the station panel.
- A driving client feels the round trip: the bus is not predicted (A04).
- A client's own walking by hand is predicted (`OwnWalk`): the picture moves at once and eases onto the host's position after letting go. Not predicted: the ladder, number-key walks (the host walks you) and stumbling from the bus, so a hard brake can show as a correction.
- Passenger walking is animated on each screen separately; positions inside the bus can differ slightly between players.
- Crew (BL-03): the host walks every body (`CrewRoster` over `CrewWorld`) and sends their positions 20 times a second (`ObjectState`, unordered, with its own message number).
- The transport has one order for its whole `UnreliableSequenced` channel. Only the bus state may use it from the host: a second kind there gets one of the two thrown away whenever they overtake each other (found and fixed 2026-12-11; about 45 % of bus states were lost under jitter). Clients send walking input with the driving axes at 30 Hz and ask for a station with the same request as before; their body then walks there.
- A walk started by a number key squeezes past a colleague when it is stuck; walking by hand does not.
- No host discovery or session browser: the address is typed in (not possible with a gamepad alone; the last address is remembered).
- Menus use the engine's built-in font and plain panels; no icons yet. No audio settings (there is no sound) and no key rebinding.

## Checks
```powershell
python Tools/Validation/net_smoke.py
```
```powershell
python Tools/Validation/net_smoke.py --loss 0.10
```
```powershell
python Tools/Validation/net_smoke.py --loss 0.05 --delay 60 --jitter 40
```
All start eight copies of `Game/Build/TerribleTransit.exe` on this PC.

## Two computers (not yet run)
Copy `Game/Build` and `Tools/Validation/two_pc.ps1` to the second PC, same network. On the first:
```powershell
powershell -ExecutionPolicy Bypass -File Tools/Validation/two_pc.ps1 -Role host
```
On the second, with the address the first one printed:
```powershell
powershell -ExecutionPolicy Bypass -File two_pc.ps1 -Role join -Address 192.168.1.10
```
