# DR-0034: director events in network shifts, and serious night incidents (host tag 10)

Date: 2026-12-30. Status: implemented and integrated; engine-free tests pass under `dotnet test`; the Unity tests and a
two-PC check have not been run at the time of writing. All numbers are PROVISIONAL (assumed, not tuned by play).

## Director in co-op

- The Event Director now runs on a network host as well as offline, and **replaces** the older road events (`ShiftEvents`)
  wherever `DirectorEvents` is on. Running both would double the faults and give two HUD voices. The older events remain only
  where the director is off (automated runs).
- It is told the crew it has (`CrewScaling`): players = crew, at least 2; Friendly Force 1, 0.75, 0.5, 0.25 for crews of
  1 to 4 and 0 from 5. A join or leave changes this mid-shift (`TransitEventDirector.SetCrew`).
- Clients are told of running and ended events in host tag 10 (`NightWire`) and draw the same tells, effects, lines and
  outcomes. The bonus is booked by the host and reaches clients in the receipt, as before.
- Station requirements are unchanged: what a station has to do is still only done from that station.

## Serious night incidents

A separate state machine (`Passengers/NightIncidents.cs`), not new `IncidentKind` values: it has stages, several answers and
endings that the walk-up-and-work `IncidentBoard` cannot express, and keeping it apart leaves the level balance simulation
(`CampaignSim`, `IncidentBoard.Plan`) exactly as it was.

- Night shifts and night skies only, about one in two, at most one per shift, 40 to 150 s in, only in a played game.
- Kinds: intoxicated (40 %: confused, unsteady, unwell, refusing to leave), aggressive (30 %), medical (20 %), demand for
  money (10 %). No weapon is shown, the player never fights, nothing is graphic.
- Answers, by role: talk calmly (on foot beside them), radio dispatch / call police / call an ambulance (driver, navigator,
  supervisor, or anybody who is alone on the bus), stop and secure (driver, bus standing), keep others clear (on foot), hand
  over the money (beside them, or the driver).
- Once it has started nothing is rolled: the ending follows from the answers, their timing, whether the bus stands (services
  only board a standing bus, sooner at a stop) and how hard it is driven.
- Consequences, booked once by the host: robbery money (up to 60, `TrySpend`, clamped to the balance), reputation +5 / -5 /
  -10 (never below the rank already reached), a mistake on the shift when somebody is hurt, passenger mood, door wear when the
  bus is damaged. "Shift delayed" is recorded when the bus stood more than 20 s; the delay itself is the time the crew lost.

## On screen and keys

A card under the crew list, only while something is wrong, lists the minor incidents and the serious one with its answers.
New bindings `trouble.next` (9) and `trouble.do` (0). The action button beside the person also talks to them. The results
ticket carries an incident report.

## Also

The fine of an ignored smoker is now charged (host, once, clamped to the balance); before, it was only defined.

## Wire

Host tag 10 (`NetExtras.Events`) with the whole state (at most about 110 bytes), sent with the status message while there is
something to say and in a full resend. Client tag 4 (`NetExtras.IncidentAnswer`): incident serial and action. No
`CrewCommand` changed. The wire format number is bumped by the fuel change (10 to 11) and not again here.

## Not covered

- A serious incident is in the checkpoint since later on 2026-12-30 (checkpoint format 6): it goes on after a resume, and one that had ended
  is not dealt out again. Before that change the kept passenger's destination made a checkpoint taken during an incident unrestorable.
  Director events still start again after a resume.
- No pad button is free, so a pad chooses with D-pad up and gives the answer with D-pad down, only away from the driver's seat and the
  door station, where the D-pad keeps its own job: a pad player there leaves the seat to answer. Not tried on a real pad.
- Police and ambulance are boxes with a flashing light behind the bus: no crew figures, no road driving.
- No added night lighting.
