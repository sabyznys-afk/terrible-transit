# EX-passengers: rider variety (Phase 2)

Branch `agent/expansion/EX-passengers`, from 473fd13. Evidence rung: **implemented**. Not integrated, **not yet tested**.

## What existed
16 named archetypes with distinct behaviour (`ArchetypeBehaviours`), rule cards, needs board, looks, seat/ramp/escalation logic in
`PassengerSimulation` and `BoardingFlow`. The demo picks archetypes uniformly at random; no time or place demand, no bus/stop access model.

## What was added (`Game/Assets/Scripts/Passengers/`)
- `RiderProfile.cs`: 11 segments (commuter, student, elderly, tourist, office worker, parent with child, luggage, wheelchair, mobility aid,
  in a hurry, cyclist): walk speed, door time, queue jump, seat preference, room needed, step-free need, priority entitlement, courtesy,
  crowd/jolt/noise/lateness sensitivity, complaint timing, patience, figures that may play them.
- `RiderBehaviour.cs`: segment laid over archetype temperament, one per rider. Archetype id (figure, wire format) is unchanged.
- `RiderDemand.cs`: time bands, weekday/weekend, match/concert/festival, place kinds, journey reasons, destinations; seed-deterministic per stop.
- `Accessibility.cs`: bus fit-out, stop access verdicts, timed ramp, wheelchair/pram/bike/luggage spaces, priority-seat yielding.
- `RiderReactions.cs`: lateness/crowding/seat/rough-ride complaints, patience at stops, exit order and door times.
- Tests: `Tests/EditMode/RiderEcosystemTests.cs`; new project `Tests/Passengers.DotNet/Passengers.Tests.csproj`.

One edit to an existing file: `PassengerSimulation.Step` multiplies `BoardingSeconds` by `IBoardingPace.BoardingPace` (1 for existing behaviours).

## Integration (nothing calls the new code yet, so players notice nothing until this is done)
| Who (owner of `DemoShift` / Game) | Call |
|---|---|
| Stop population (constructor, `AddCrowdAt`) | `RiderDemand.AtStop(seed, DemandContext.At(hour, day, event), places, stop, count, nextId, bikes)`, then `spec.CreateAgent(Card)` |
| Places per stop | map the city's `DistrictType`/`ZoneKind` to `PlaceKind` |
| Door timer in `Tick` | `DoorFlow.BoardSeconds(_pending[0]) / doorEfficiency` |
| Boarding check | `AccessRules.Check(...)`; `SpaceLedger.Reserve` on boarding, `Release` on `Sim.Alighted` |
| Ramp | `RampController.Deploy/Tick/Stow`; write `WorldValue` to `bus.ramp_deployed` (today fixed at 1); no departure unless `SafeToMove` |
| Priority seats | `PrioritySeating.TryMakeRoom` (conductor prompt) |
| Each tick | `RiderReactions.Step(dt, Sim, latenessSec, occupancy, lurch)`; count `Complained` as complaints |
| Waiting riders | drop those where `RiderReactions.GivesUpWaiting` |
| Gait / crowd owner | `RiderBehaviour.TryProfile(a, out p)` then `p.WalkSpeedMps`; `DoorFlow.ExitOrder` |
| HUD / localisation owner | keys `passengers.segment.* / journey.* / complaint.* / access.*` (no strings added) |
| Checkpoint | `DemoShiftCheckpoint` rebuilds agents without a segment; regenerate from the seed with `AtStop`, or save segment and destination |

Using generated riders changes the crowd mix and pace, so campaign balance (`Tests/Balance.DotNet`) must be re-run after integration.

## Test results
None. `bash D:/TerribleTransitCo/phase2/gate.sh dotnet test Tests/Passengers.DotNet/Passengers.Tests.csproj ...` was tried once and returned
exit 75 ("test window open, not run"). Nothing has been compiled: no dotnet test, no `unity_typecheck.py`, no Unity run.

## Not verified / left
- Compile and run the tests, then typecheck (`--out D:/TerribleTransitCo/phase2/tc-passengers`). Expect possible compile or assertion fixes.
- All numbers are assumed design values: not measured, not balanced, not playtested.
- No bicycle, stick or child figure exists; those segments borrow the 16 figures. Child is a count (`Persons = 2`), not an agent.
- `Persons` is checked by `AccessRules` only; the simulation still counts one.
- The new test project is not added to `run_all.py` / CI.
- `.meta` files were written by hand (GUID derived from the path); Unity has not imported them.

## Integrated on agent/expansion/EX-gameloop

This section replaces the statements above that say it is not integrated. Evidence: see the branch's report for what was
compiled and tested.

- Free driving and fixed lines in played games (`RiderSegmentsOn`); not levels, contracts or the night shift.
- Hooks: `DemoShiftRiders.cs`, `DemoGameRiderSegments.cs`. Fixed lines feed the riders their lateness.
- Not done: kerb refusals (bike space, ramp), riders giving up at a stop, exit order at the door. Campaign balance is
  untouched because levels keep their crowd.
