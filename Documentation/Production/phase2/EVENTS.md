# Phase 2: gameplay and events (branch agent/expansion/EX-events, base 473fd13)

Evidence level: implemented only. **Nothing here has been compiled or tested.** The one test run tried was refused by the
gate (test window open). No Unity run, no type check. All numbers are PROVISIONAL (assumed, not tuned by play).

## What existed
36 station events with director and runner (E03/E04), older road events, breakdowns, eight minor passenger incidents, four
night incidents (DR-0034), recovery. The station events ask for a task; only the night incidents offered a choice.

## Added (Game/Assets/Scripts)
- `Events/DecisionCatalog.cs`: 20 decisions (road, passenger, vehicle, operations), 2 or 3 options each, with delay, money,
  reputation, safety, mood, risk and bus effects.
- `Events/DecisionRunner.cs`: host-only offer, choice, carry out (stand or creep), outcome; seeded risk; Friendly Force softening.
- `Events/ShiftContext.cs` (time of day, weather, difficulty, hills, special event), `Events/EventVariety.cs` (no recent repeat,
  no repeated pair), `Events/ShiftLedger.cs` (account for Economy/Meta), `Events/ShiftHappenings.cs` (puts it together).
- `TransitEventDirector.WeightOf`: optional context weight; unset it behaves as before.
- `Events/decision_strings.en-cs.txt` (Czech not checked by a native speaker), `Game/GameDecisions.cs` (game glue),
  `Events/Tests/EditMode/DecisionTests.cs`.

## Integration (none of this is called by the game yet)
1. In `DemoGameLive.NewShiftSystems`, after `Runner` is created: `NewHappenings();`
2. In `DemoGameLive.TickDirector`, after `Runner.Tick(dt)`: `TickHappenings(dt);`
3. In `DemoGameLive.StopDirector`: `Happenings?.End();`
4. HUD (other owner): show `Happenings.Runner.Running` (`Spec.TitleKey`, `Spec.OptionKey(i)`, `SecondsLeft`, `Phase`) and call
   `ChooseDecision(option, station)`; on `Runner.Ended` show the result key. Merge the strings into the tables first.
5. Career: read `Happenings.Ledger` or listen to `Ledger.Recorded`. Nothing is booked into the wallet by this code.
6. Context: `ContextFor` maps the level sky; `Hills` and `SpecialEvent` are never set yet.

Without step 4, do not switch on steps 1 and 2: unanswered decisions still cost.

## Co-op and resume (not done)
No wire change was made. Clients cannot see or answer decisions: the net owner would need to carry `ShiftHappenings.Sights`
(`DecisionSight`) host to client, and (instance, option) client to host, checked with `Choose` using the sender's station.
Until then use it offline only. Open decisions and the ledger are not in the checkpoint.

## Not covered
Fuel shortage (the fuel system of DR-0033 has its own play), lost-property pickup objects, emergency vehicle and road-work
visuals, sounds. `Sights` does not send the work progress.

## Next checks
`bash D:/TerribleTransitCo/phase2/gate.sh dotnet test Tests/Events.DotNet/Events.Tests.csproj`, the same for
`Tests/Recovery.DotNet`, then `Tools/Validation/unity_typecheck.py` and `validate_content.py`.

## Integrated on agent/expansion/EX-gameloop

This section replaces the statements above that say it is not integrated. Evidence: see the branch's report for what was
compiled and tested.

- `DecisionsOn` is set for played games. Prompt: `DemoGameCalls.cs`, `TransitOverlayCall.cs`; asked offline and by a
  host who is alone. Network clients and co-op see no decisions.
- The ledger's totals are carried over a level's legs and booked by the career alone; without the career (demo) nothing is booked.
