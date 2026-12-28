# DR-0022: a played bus's doors move only when somebody presses

Date: 2026-12-28. Status: implemented. Owner: asked for it after a playtest ("doors must never open automatically").

## Before

An unmanned door was opened and closed by Clunky Auto at every stop. Boarding figures started walking after the simulation had
boarded them, so the door could shut in front of them and they walked through it.

## Now

- Played game: `DemoShift.AutoDoors` is off. The driver and the door operator have a door button (`station.doors`, default M, D-pad up).
- A figure walking in or getting off makes the doorway busy: the button is refused ("Somebody is still in the doorway") and a door
  already closing opens again. A figure stuck for 30 s no longer holds the door.
- The driver's instrument shows the door state and the key.
- The shift clock stands while the simulation is done boarding and only figures are still walking through the open door. Without
  this the walk in and out added about two minutes to a demo shift (bot: 10.7 min before, 12.6 min after, limit 12.7), so
  calibrated time limits would no longer hold.
- Automated runs and the balance simulator keep automatic doors.
- Network: new crew command `Doors` = 10; transport protocol version 2 (a build with version 1 cannot join).
