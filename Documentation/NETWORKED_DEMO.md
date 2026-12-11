# Networked demo (first version, 2026-12-11)

## Scope
One shift played by a host and up to seven clients on a local network, with the existing session layer (`SessionService`, A02) and the existing station classes. No new station system, no replicated physics frame.

## Acceptance criteria and state
| Criterion | State | Evidence |
|---|---|---|
| Host a shift, join by IP address, ready, start | done | `NetworkPlayModeTests`, `net_smoke.py` |
| Eight players, one per station; a taken station is refused | done | `net_smoke.py`, `NetworkPlayModeTests` |
| A client's station buttons and driving act on the host's shift | done | same |
| Clients see the same bus position, doors, passengers, music and crew list | done (bus within a few metres between processes) | same |
| A leaver's station goes back to automatic; clients return offline when the host quits | station: tested. Host loss: implemented, **not tested** | `NetworkPlayModeTests` |
| 10 % packet loss does not break the shift | done on loopback | `net_smoke.py --loss 0.10` |
| Two real computers | **not tested** | |
| Latency (delay and jitter) | **not tested** | |
| Reconnect after a dropped link, late join, host migration | **not implemented** | |

## How it works
- The host (and the offline game) runs the simulation and fills a `ShiftView`: everything a screen shows. `ShiftHud` and `PassengerCrowd` read only that, so host and client draw with the same code.
- `CrewLink`: the host sends the scalar part 20 times and the passenger list 10 times a second (unreliable; under 1000 bytes). Clients send station requests (reliable) and driving axes 30 times a second. The host validates; a client never changes the simulation.
- `UdpTransport` implements `ITransportAdapter`. It has no encryption and no NAT traversal: **development and LAN only**. Steam (A01) is still the shipping transport.
- `NetPlay`: the small window (N, or Back on a gamepad). Port 47700 (UDP). Windows may ask for a firewall permission when hosting.

## Known limitations
- A client who drives has no speed-limit and next-stop driver HUD, only the speed in the station panel.
- No prediction: a driving client feels the round trip. On a real network this needs A04.
- Passenger walking is animated on each screen separately; positions inside the bus can differ slightly between players.
- Players are not visible: there are no crew characters (BL-03, A03).
- The join window is plain engine UI and shows no host discovery.

## Checks
```powershell
python Tools/Validation/net_smoke.py
```
```powershell
python Tools/Validation/net_smoke.py --loss 0.10
```
Both start eight copies of `Game/Build/TerribleTransit.exe` on this PC.
