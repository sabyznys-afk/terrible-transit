# Playtest regression report

Draft, written 2026-12-29. Follows [PLAYTEST_AUDIT_2026-12-28.md](PLAYTEST_AUDIT_2026-12-28.md), the audit of the
owner's playtest of build `F09-4813a1e`.

**No fix has been manually verified.** "Regression checked" below means by automated test only.

## Test runs

Recorded figures from the development PC. No raw result files for these runs are committed.

| Run | Suite | Total | Passed | Failed | Skipped |
|---|---|---|---|---|---|
| At `d59efb2` | Unity EditMode, full | 2875 | 2871 | 0 | 4 |
| At `d59efb2` | Unity PlayMode, full | 452 | 447 | **1** | 4 |
| After `5dabca2` | Unity EditMode, full | 2879 | 2875 | 0 | 4 |
| After `5dabca2` | PlayMode: level and HUD classes plus the one failing network test | 62 | 59 | 0 | 3 |

- **The full PlayMode suite has not been rerun since `5dabca2`.**
- Balance gate: passed. This is **model output** from a simulator, not a measurement of play.
- Two physical PCs: not tested. Windows build of this commit played by hand: no record.

### The knock failure

`NetworkPlayModeTests.A_Thrown_Case_Knocks_A_Passenger_Over_On_Host_And_Client` failed now and then. A client dropped a hit
that reached it while its own figure could not fall, for example half way down a step. It now keeps the hit for a short time and
plays it when the figure can. The test has a second case that puts the figure half way down a step on purpose.

## Issues from the playtest

Stages: **I** Implemented, **A** Automatically tested, **S** Seen working in the game (committed picture), **M** Manually verified,
**NYV** Not yet verified.

| ID | Issue | State at `5dabca2` | Stages | Check by hand |
|---|---|---|---|---|
| P-01 | Bus moves by itself | Fixed in tests | I, A | Leave the wheel while moving and while stopped; wait two minutes |
| P-02 | Manual gearbox with Q selector | Done in tests; no gamepad access | I, A | Q, pick each gear, try reverse while rolling |
| P-03 | Doors open by themselves | Fixed in tests | I, A | Stop and wait; open and shut with M, as host and as client |
| P-04 | Passengers pass a shut door | Partly: leaving passengers wait and the door is held; a figure walking in does not check the door; 30 s give-up | I, A (part) | Press the door button during boarding; watch from a client |
| P-05 | No exit, no sprint, stuck in seats | Done in tests: walk round the standing bus only | I, A | Leave, sprint round, try E away from a station, try to drive off with someone outside |
| P-06 | Start Day 1 puts you in a seat | Fixed in tests: Start day, a picked level and the next day begin in the garage; Free drive and "play again" start at the wheel ([DR-0025](../Decisions/DR-0025-depot-preparation.md)) | I, A | Start Day 1 from the title, prepare, board, drive off |
| P-07 | Lag in quiet play | Open; causes are unproven. See [PERFORMANCE_REPORT.md](PERFORMANCE_REPORT.md) | NYV | Play the Windows build for ten minutes on the screen where it lagged |
| P-08 | No rear view | Built and tested; not looked at | I, A | Read both mirrors at 1080p; hold Left Ctrl |
| P-09 | Passengers fall out of nowhere | Partly: sway, higher fall limit, people who get up walk back, heads turn towards the bus | I, A (part) | Brake normally and hard with people standing; watch somebody get up |
| P-10 | Stops along one line | Open | NYV | |
| P-11 | Navigator does nothing | Open: a text list of next stops, no choices | NYV | |
| P-12 | Title has too many rows | Open | NYV | |
| P-13 | "Continue (day 1)" | Open | NYV | |
| P-14 | HUD card placement | Open | NYV | |
| P-15 | Sign letters of different sizes | Changed; not looked at | I | Watch one sign while driving away from it |
| P-16 | Broken brick on buildings | Changed; not looked at | I | Walls near and far |
| P-17 | Mountains, clouds, streets | Changed; not looked at (.NET tests for hills and kerbs are committed) | I | Horizon, sky, road up close and several hundred metres out |
| P-18 | Late pop-in | Changed; not looked at | I | Watch furniture and parked cars ahead at speed |
| P-19 | Bus looks toy-like | Model reworked; a second variant exists and is not wired into the game ([report](KREA_ASSET_PRODUCTION_REPORT.md)) | I, A (prefab), S (Unity pictures of the variant) | Walk round and through the bus, and view the roof |
| P-20 | Round heads, odd eyes | Heads and faces reworked; not looked at | I, A (rig and prefabs) | Close look at passengers and crew |
| P-21 | City feels empty | Partly: walkers and oncoming cars, no collisions | I, A | Drive a full line; watch the pavements and the other lane |
| P-22 | Morning rush scenarios | Partly: time of day and due times, display only | I, A | Arrive early and late; compare with the result card |
| P-23 | Vague roles | Open | NYV | |
| P-24 | City inventory with screenshots | Open | NYV | |

Audio is out of scope by the owner's instruction.

## Behaviour changed on purpose

Check that these do not read as new faults:

- An empty driver seat no longer lets the bus carry on, so a small crew cannot leave the wheel.
- The entertainer's PA moved from Q to J.
- The bus will not move while anybody of the crew is outside.
- A full service brake no longer throws an average standing passenger down.
- Network protocol 3 and wire format 10: older builds are refused. Host and client must run the same build.

## Gaps in automated coverage

- No test walks a crew from a depot start into the bus and drives off.
- No PlayMode test presses the door button as a client.
- No test has a figure boarding when the door is shut.
- Automated model checks do not judge looks, and no test measures frame time with mirrors and street life.
- Loopback host and client run in one process; this does not stand in for two PCs.

## Order for the next playtest

1. P-06 (the whole walk from the garage to driving off), P-01, P-03, P-04.
2. P-02, P-05, P-08.
3. Visual items P-15 to P-20 and P-21.
4. A two-PC session, including a thrown suitcase hitting a passenger, watched on both screens.
