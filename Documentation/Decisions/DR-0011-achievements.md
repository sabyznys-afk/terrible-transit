# DR-0011: achievements system and the 50 definitions (E08)

Status: **PROPOSAL, awaiting owner confirmation.** Written under the delegation in DR-0010. The system (mechanism) is built and tested; the list of 50 achievements, their names, thresholds and texts are the agent's proposal and every number in them is PROVISIONAL.

## Decision
- New engine-free assembly `TerribleTransit.Achievements` (`Game/Assets/Scripts/Achievements`). It references only Contracts.
- An achievement is **data**: an id, a group and one to three clauses (`fact >= n` or `fact <= n`). All clauses are checked against **one fact batch**, the facts reported for one moment (shift end, level end, recovery finished). A fact that was not reported satisfies no clause, including an at-most clause.
- Facts are **snapshots** (running totals from the save, or this shift's value), never deltas. Replaying a batch therefore cannot count anything twice.
- `AchievementService` consumes batches. "Exactly once" means: the `Unlocked` event fires once per id for the life of the saved set, a replayed batch or a reload followed by a replay does nothing, and the platform is asked to unlock an id once; only `SyncWithPlatform()` retries ids the platform has not confirmed (offline start), and it adopts ids the platform already holds without an event.
- Persistence: `AchievementProgress.Write()/TryParse()` is one save string field, `1|id,id,...` in catalogue order. A damaged string, an unknown id or a duplicate refuses the whole string (fresh set), as `LevelProgress` does. **No wire or contract change**; the only platform calls are `UnlockAchievement` and `IsAchievementUnlocked` from `IPlatformService`. The Steam wrapper stays I02.
- Localisation keys: `ach.<id>.name` and `ach.<id>.desc`; `{0}` in a description is the first clause threshold. Proposed en and cs texts: `Documentation/Production/data/achievement_strings.json`.

## The proposal (50)
Shift 13: first_shift, shifts_10, shifts_50, shifts_200, five_stars, streak_5, streak_15, nobody_left_behind, full_bus_day, every_stop, time_to_spare, dented_not_dead, spotless_bus.
Economy 13: first_thousand, ten_thousand, hundred_thousand, big_fare_day, lifetime_fares, rank_3, rank_6, rank_10, chaos_cap, chaos_stamps, first_upgrade, upgrades_10, second_bus.
Stations and events 10: stations_3, all_stations, first_event, events_25, event_collector, event_master, calm_under_fire, meet_the_crowd, vip_first, vip_25.
Level progress 9: level_1, level_5, level_10, level_20, free_mode, first_try_10, stubborn, stage_1, stage_3.
Recovery and crew 5: back_on_the_bus, survived_the_drop, recoveries_10, full_crew, helping_hand.

## Open points for the owner
1. Confirm, change or replace any of the 50, and their thresholds (all PROVISIONAL, none playtested).
2. `all_stations` (8 station kinds), `event_collector`/`event_master` (10 and 20 event kinds), `meet_the_crowd` (6 passenger kinds) assume counts of content that is not final; they must be re-checked against the real content lists.
3. The game must report the facts. Not yet reported by anything: StarStreak (needs a save field), LevelFirstTryPasses, LevelAttemptsSingle (derivable from `LevelProgress.Attempts`), CrewAssists, EventTypesSeen, StationTypesUsed, PassengerTypesDelivered, VipDelivered, ChaosBonusCapHit. Wiring is integration work in the Game assembly and the I02 wrapper.
4. Steam achievement ids must be created in Steamworks with these ids (that is outside the agent's reach).
5. Achievement text and icons: no icons exist; any icon made later is a candidate awaiting owner approval.

## Evidence
`dotnet test Tests/Achievements.DotNet`: 26 tests, including trigger of all 50 in test mode, a missed/missing-clause check per clause, and exactly once over 1000 random shift replays with random reloads against an independent oracle. The same test source is the Unity EditMode suite; Unity has not been run (evidence rung: automated tests passed in .NET only).

## Integration (2026-12-17, still PROVISIONAL)
`DemoGameAchievements.cs` (Game assembly, host and offline only) creates the service, loads the progress string from the company save field `achievements` and a shift counter from `achstats` (`1|<shifts>`), and reports a fact batch after each booked shift and each passed level. An unreadable field is left as it is in the file and nothing is reported for it. A new key `achievement.unlocked` shows the notice. The platform behind the service is the in-memory `MockPlatform` until the Steam wrapper (I02) exists, so nothing reaches Steam. Facts reported today: ShiftStars, ShiftsCompleted, PassengersDelivered, PassengersLost, ShiftFareCash, AllStopsServed, CrewSize, CashBalance, Rank, StageReached, LevelsPassed, FreeModeUnlocked. All other facts (see open point 3) are unset, so achievements that need them cannot fire yet. The save field is an extra dictionary entry, not a format version change; no golden fixture was changed. Compiled with Unity's Roslyn against the Unity DLLs (all 49 assemblies); never run in Unity; no EditMode test exists for the wiring itself.

## Flag (2026-12-19)
The facts listed under Integration are reported as before, so achievements keep unlocking in a played game. Four further facts (ChaosStamps, BusesOwned, BusDamagePercent as mean system wear and only with breakdowns on, LevelAttemptsSingle) are behind `DemoGame.ExtraAchievementFacts`, **off by default**, until they have been seen in play.
Still without a source, so these cannot fire in the game: StarStreak, SecondsToSpare, EventsSurvived, LifetimeFares, ChaosBonusCapHit, UpgradesBought (the garage sells only buses), StationTypesUsed, EventTypesSeen, EventsTotal, PassengerTypesDelivered, VipDelivered, LevelFirstTryPasses, RecoveriesTotal, RejoinedMidShift, ShiftFinishedAfterRecovery, CrewAssists.

## Fact sources (J11/E08 work, 2026-12-19; PROVISIONAL)
Added behind `DemoGame.ExtraAchievementFacts` (**still off by default**; the command-line switch `-achievementFacts` turns it on). None has been seen in play; the Unity tests for this wiring have not run. This replaces the "without a source" list above.

| Fact | Source in the game | Reading chosen (owner to confirm) |
|---|---|---|
| StarStreak | booked shifts and judged levels | 4 stars or more in a row; a failed level or contract ends it |
| SecondsToSpare | the level or contract clock at a pass | plain shifts have no clock, so never there |
| EventsSurvived, EventsTotal | Event Director events that ended | won or lost both count as lived through; aborted ones do not; road hazards are not events |
| EventTypesSeen | Event Director warnings | distinct event ids |
| LifetimeFares | cash of every judged shift, level or contract | without the chaos bonus |
| ChaosBonusCapHit | the shift's `ChaosBonus` at booking | at the 35 % cap on a fare above zero |
| StationTypesUsed | stations this player mans | at least 3 s of shift time each |
| PassengerTypesDelivered | archetypes that reached their stop or the terminus | career total |
| LevelFirstTryPasses | campaign: passed with one recorded attempt | levels, not contracts |
| RejoinedMidShift, RecoveriesTotal | a client's successful rejoin with its token | a "recovery" is a dropped connection, as the texts say |
| ShiftFinishedAfterRecovery | the shift a client rejoined reaches a result | the client reports the host's stars, so star-only achievements (five_stars) can unlock there too |
| CrewAssists | the supervisor's rest call that relieves somebody else | the only action that is plainly a help to another crew member |

The totals are kept in a new save field `achcareer` (one line, `AchievementCareer`); they count from the first time the switch is on. A line this build cannot read is left as it is. No save-format version or wire change.

**Still without a source, so these cannot fire: VipDelivered (`vip_first`, `vip_25`; no passenger is a VIP) and UpgradesBought (`first_upgrade`, `upgrades_10`; the garage sells only buses).** Adding either would be new gameplay.

## Client rewards (2026-12-25, PROVISIONAL; the owner may revert)
The owner was asked whether connected players should get achievements, money and progress; the answer was "keep working, finish it now", which was read as agreement to the recommended "yes". The change is one commit so that it can be reverted alone.

This replaces "host and offline only; a client never books a shift" above and, for money and progress, the "booked by whoever runs the simulation" reading of DR-0006.

- After its own booking the host sends every other player a `ShiftReceipt` (host tag 8, wire format 7): the shift id, kind (shift, level, contract), verdict, stars, cash, chaos bonus and the few figures the achievement facts need. It is said again every 2 s while the results stand.
- A receiver books it into **its own** save: cash and bonus, reputation, rank and rolling stars; a plain shift counts in its company (`Company.Record`), a level in its campaign (`LevelProgress.Credit`); a contract only pays. Money is claimed in the wallet under the host's shift id, so a repeat, a rejoin or a restart books nothing.
- Paid: whoever was aboard at the verdict or left during the shift and came back. Somebody who joins after the verdict is told and not paid.
- No receipt is sent when the host closes the game: the others may resume and finish that shift, and a failed booking under its id would cost them the pay. Limit: somebody who drops and only rejoins after the host has ended the shift lands in the lobby and is not paid.
- The amounts are the host's (the figure on the result screen). The client's own company stage does not rescale them.
- Achievements on a client use the same facts from its own company; what only the host's simulation knows (events, stations, bus damage) is not reported, so those cannot unlock for a connected player yet.
- A save is kept by each player and nothing checks the host's figures beyond their range: a modified host can hand out money. Acceptable for a co-op game with no shared market; revisit if anything becomes competitive.

Evidence: `CrewRewardsTests` (9, engine-free, run in the cloud). The wiring in `DemoGame`/`CrewLink` compiles and has not run; it needs two machines or two editor instances.
