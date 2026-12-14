# To-do list

Updated 2026-12-13. Source of truth for task status: `AI/Registry/state.json` (8 done, 28 in progress, out of 133 planned).

## Next, in order

- [x] **Ragdoll on `main`:** 12 of 12 PhysX tests pass since the bone spin is capped at 7 rad/s (joint overshoot 42 to 5.7 degrees; the foot no longer sinks). PR 2 is superseded, still open.
- [ ] **Ragdoll, still to do:** use it in the game (a fall that knocks a passenger or crew member over), replicate it, test it inside the bus and against other players, measure it in the player build. Hard-hit result is MEASURED on PGS only.
- [x] **First playable scene:** `Assets/Scenes/Demo.unity`, driver only.
- [x] **Stops and passengers in the demo:** boarding, alighting, fares, moods. Numbers are provisional.
- [ ] **Try the demo by hand:** keyboard and gamepad controls are not covered by automated tests.
- [x] **Doors and conductor as playable stations, end-of-route summary.** Passenger seat counter bug fixed.
- [x] **Mechanic and entertainer in the demo:** engine heat, fuel, tyres, fuse; radio and karaoke change moods.
- [x] **All eight stations are playable in the demo** (first rough version).
- [x] **Decided (2026-12-10): 14.5 m city bus** with eight crew stations ([DR-0004](Documentation/Decisions/DR-0004-city-bus-14m5-eight-station-layout.md)) and the **Toybox Transit** style ([DR-0005](Documentation/Decisions/DR-0005-g01-toybox-transit-art-direction.md)).
- [ ] **G01 production art:** bus, passengers, city revision, HUD ([tracker](Documentation/ART_PRODUCTION_TRACKER.md)). Nothing is production until it passes all seven gates and you approve it.
- [ ] **Your call:** approve or reject the four art benchmarks (bus, passenger, building bay, bus stop); open defects are listed in the tracker. No further assets are made before that.
- [ ] **Your call:** approve or reject the city visual upgrade (weather with night, haze and mountains, signs, street detail, finished building backs), a candidate on `agent/G/G01-visual-renaissance` ([before and after](Documentation/MEGACITY_VISUAL_VALIDATION.md)). Open: straight city edge, repetitive outer districts, faceted mountains, duplicate HUD layer, no quality settings; motion, memory and GC unchecked ([limitations](Documentation/MEGACITY_VISUAL_RENAISSANCE.md#limitations)).
- [ ] **Your call:** approve or reject megacity expansion 3.0 (industry, parks, forests, monuments, sculpted facades), a candidate on `agent/G/G01-visual-renaissance` ([validation and open defects](Documentation/MEGACITY_EXPANSION_VALIDATION.md)).
- [ ] **Your call:** prop budget, 3,000 triangles (toolkit profile) or 800 (acceptance criteria).
- [ ] Look into the crew walk door test that timed out once (6 mm short) and passed on rerun.
- [x] **Playing together over a local network:** host and up to seven clients, new HUD in the G01 style, English and Czech ([net check](Tools/Validation/net_smoke.py), [performance](Reports/perf_demo.md)). Tested as eight programs on one PC only.
- [x] **Delay and jitter simulation; a lost-state bug it found is fixed.**
- [x] **A joined player's own walking answers at once** (prediction, tested with a 0.3 s round trip; not felt by a person yet).
- [x] **Joining a running shift and coming back after a drop** (not tested on two computers).
- [x] **Results screen explains the stars.**
- [ ] **Open question:** a bus without a driver keeps rolling at its last speed and never stops at stops. Intended, or should it stop?
- [ ] **Multiplayer next:** two real computers (script ready: `Tools/Validation/two_pc.ps1`); try Rejoin by pulling a real cable; client-side smoothing of passengers and prediction for the driver (A04); Steam transport (A01).
- [x] **Walking crew (BL-03):** walking, collisions, doors, ladder, first person, shown to all players. Tested by automation only.
- [ ] **Walking crew, still to do:** try it by hand; crew models and animations (passenger rig for now); passengers as obstacles.
- [x] **Roof work and feedback:** luggage is shown on the rack and strapped from there; messages when a station is taken or you are walking to it; gamepad ladder (LB) and view (right stick press), not tried with a real gamepad; first-person look up and down.
- [ ] **Your call after trying it:** recommendations R1 to R5 in the [balance review](Documentation/PROGRESSION_BALANCE.md).
- [ ] **Your call after trying it:** two people cannot pass each other in the rear aisle. A number-key walk squeezes past when stuck; walking by hand does not.
- [x] **Menus:** title, join, crew room with station choice, pause, settings (language, display, interface size, steady camera), connection errors.
- [x] **Results and progression (demo):** stars and pay at the end of the route, saved company, stages, your rule of 3 good shifts in the last 5 ([DR-0006](Documentation/Decisions/DR-0006-od01-stars-rule.md)).
- [ ] **Progression, still to do:** judge the star formula and stage numbers by playing (all provisional); close E01 and build E02 proper (three currencies, Chaos Bonus, duplicate protection, company save shared with the crew); leaving before the end books nothing.
- [ ] **Menus next:** tutorial, session browser, audio settings (needs sound), key rebinding, rounded font and role icons.
- [x] **Sound layer:** mixer, voices, engine, street, radio, door, fare and footstep sounds, volume settings. All placeholders ([AUDIO.md](Documentation/AUDIO.md)).
- [ ] **Sound next:** recorded sounds and music, menu tune, listen and tune by ear, AudioMixer asset.
- [ ] **Demo next:** navigator detour choice (needs a route with a branch); rest calls for the supervisor.
- [x] **B01 benchmark made repeatable:** own physics scene and the 5 s settling rule you had decided; limit unchanged ([DR-0003](Documentation/Decisions/DR-0003-b01-benchmark-physics-scene.md)).

The ragdoll work is on the branch `wip/c02-ragdoll`, not on `main`. B01 evidence: [Reports/b01_profiler_evidence.md](Reports/b01_profiler_evidence.md).

## Art pipeline (WN01)

- [x] Tools pinned and installed, Goal Planner set up, three asset proofs imported into Unity ([matrix](ASSET_PIPELINE_TOOL_COMPATIBILITY_MATRIX.md), [recipes](ASSET_PIPELINE_RECIPES/README.md)).
- [x] Bus, passenger and street are in the demo (your go-ahead, 2026-12-10). The art style bible (G01) was approved later the same day (DR-0005).
- [x] Sitting, walking and falling passengers, eight models.
- [ ] Eight more passenger models; measure frame time on a weak PC.
- [ ] Textures for street and bus; fix rock colour and the Potemkin corner facing; passenger Humanoid retargeting.
- [ ] Legal check of output rights from the GPL modelling tool (Sculta) before release.

## In progress

- [ ] A02 lobby: real screens, Steam transport (a plain UDP one works on a LAN), late join, host migration
- [ ] C10 driver: audio, feel tuning after playtest, new Input System
- [ ] C11-C17 other stations: connect to the bus, passengers, HUD and audio
- [ ] F02 menus: real UI built; open: results buttons, garage, route choice, rejoin
- [ ] H03 music: audio files and AudioMixer
- [ ] T002 project setup: package versions and CI

## Not started (selection)

- [ ] A03 player movement inside the moving bus
- [ ] A04 bus replication and driver prediction
- [ ] E02 currencies, Chaos Bonus, star rating
- [ ] F03 HUD: ping wheel and Needs Board (station panels exist)

## Needs the owner

- [ ] Allow switching Unity input handling to "Both", so gamepad and new Input System code can compile
- [ ] Steamworks app and AppID (I01)
- [ ] Art and audio assets
- [x] **Ragdoll into the game, first version (2026-12-12):** the blocker was worked around: `SkeletonRagdoll` puts capsules, bodies and joints on the 12 main bones of the VISIBLE passenger skeleton at the moment of a hard fall, the animator yields, the figure tumbles inside a bus shell (`RagdollWorld`: floor, walls, ceiling on a kinematic body that follows the bus), then the physics parts are removed and the pose blends into the get-up animation. Tested on the real passenger rig in a moving, braking bus (stays inside, ends low, gets up, no leftover physics) and through the crowd (hard brake gives ragdoll falls, all recover). STILL MISSING: not replicated (each machine decides its own falls from the same view, so two screens may show different falls), crew members do not ragdoll, seats and other passengers are not solid for a tumbling body, masses/limits are provisional, shell ignores the body tilt, never watched by a human (look and feel unjudged), no sound for the landing, no event or shift consequence from a fall.
- [x] **Gameplay audit 2026-12-11 (code reading, 6 areas, each finding re-checked by a second reader; nothing played by hand).** Done in this pass: passenger falls reachable with the City bus (FallMps2 4.2, per-rider balance, 4 s cooldown), wheels turn with speed, walk cycle follows real movement, music keeps its place while a menu is open, no dead voice-chat row.
- [ ] **Audit backlog, ordered (verified real unless noted):** (1) no carryable object in the playable game, grab/throw exists only in tests; (2) failed station actions give no feedback, lost luggage silent; (3) gamepad cannot look in first person (needs right-stick axes in InputManager); (4) bus is a flat slab: no pitch/roll/suspension, no lateral lurch in curves; (5) boarding passengers vanish at the stop and pop at the door, angry leavers walk through a closed door, seat chosen after boarding; (6) every shift is the same script (seed 1), every stop is a hard brake, refusing-passenger and door-jam reactions are dead code, no road incidents; (7) brake/accel/hazard sounds missing, menu/lobby silent, R restarts without confirmation; (8) standing capacity 2, rear aisle 1.035 m (two crew cannot pass), passengers have no body collision; (9) no onboarding. Balance items stay owner decisions.
- [ ] **Intermittent test:** `NetworkPlayModeTests.Host_And_Client_Share_One_Shift_Over_Udp` ("your own step shows at once") failed once in a full PlayMode run (2026-12-11, 111/112) and passed 2 of 2 alone and 110/110 in the run before. Not understood yet; suspected timing under load. Investigate before trusting that assertion.
- [x] **Carryable cases (batch 3, 2026-12-11):** three cases in the aisle; G picks up/puts down, T throws (gamepad B / left-stick click); they slide under hard braking. Solo and host only: a client cannot carry (needs grab/drop/throw commands plus the bag list in `ShiftView`). Boxes are placeholders. No gameplay purpose yet (no storage zone, no scoring, passengers ignore them): design decision needed. Never played by hand.
- [ ] **Test fragility found:** the door test and the roof-strap test depended on the phase of the autopilot (an unmanned bus never stops by itself, loose roof luggage is lost to any jolt). Both now brake the bus at the wheel first. Left unexplained: why adding the cases shifted the phase.
- [x] **Bus body on springs (2026-12-11):** `BusSuspension` pitches the body (nose dips under braking, tail squats when pulling away) and rolls it outward in corners and lane changes from the real accelerations; limits 2.2 deg pitch, 2.8 deg roll, damped (one small overshoot), 0.35 times with the steady-camera option. Standing riders also react to sideways push. VISUAL ONLY: the bus follows its route kinematically, so there are no wheel colliders, no road bumps and no per-wheel suspension travel; the wheels tilt with the body. Camera comfort and feel never judged by a human. Replicas compute the tilt from the replicated view.
- [x] **Road events (2026-12-12):** `ShiftEvents` plans pothole, low bridge, rush hour, blown fuse and flat tyre from the shift seed and the stops (same seed, same road; the seed now changes with each company shift instead of every shift being seed 1). Warned 130 m ahead (260 m with a manned navigator), then they land through existing crew logic: slow bus takes a pothole gently, manned roof saves tall bags from the bridge, mechanic fixes fuse and tyre, rush hour adds 3-5 people at the next stop. HUD notice and placeholder sounds in en/cs. 8 tests. NOT DONE: events are host/solo only (plan not in the replicated `ShiftView`; clients see the effects but not the warnings), no per-event picture or sound of its own, strengths and distances are guesses never tuned by play, no end-of-shift line for avoided/hit events, the old unused refusing-passenger and door-jam reactions are still dead code.
- [x] **Passenger boarding and leaving (2026-12-12):** a boarding passenger now walks from the waiting spot to the door (no vanishing at the stop, no popping up at the door), and somebody leaving waits at a shut door until it opens. 2 tests. STILL OPEN from audit item 5: seat is still chosen after boarding, angry leavers are not stopped by anything but the door, the walk to the door ignores other waiting people, no board/exit step animation (board_step is unused), never watched by a human.
- [x] **R asks before restarting; right stick looks around in first person (2026-12-12):** R needs a second press within 3 s; the gamepad right stick (axes "Look Pad X/Y" added to InputManager, axis numbers 4 and 5 assumed from the Xbox layout on Windows) turns the first-person view. The restart is tested; the right stick is NOT (no pad in the test, never tried by hand).
- [x] **Review fixes and new placeholder sounds (2026-12-12):** a read-only review found and I fixed: wrong shove direction when a corner throws a rider, riders never counting as settled on a moving bus, a bag hanging in the air when its carrier vanishes, bags drawn on a client where they are not replicated, no putting down or throwing a bag from the roof, a shared (not leaked) shell material, and a wrong roll direction (the body now leans OUTWARD in a corner). New placeholder sounds: ragdoll thud, road warning, road hit, suitcase whoosh, engine load follows acceleration (host/solo counters, not replicated). NOT fixed from the review: a replica gets a different tilt and velocity noise for the ragdoll shell, a replica bus teleport leaves a tumbling rider behind, road warnings and hits are not shown on clients.
- [ ] **Intermittent test, now seen in 2 of about 8 full runs:** `NetworkPlayModeTests.Host_And_Client_Share_One_Shift_Over_Udp` fails "your own step shows at once" (own position did not move in 0.15 s); passes alone 6 of 6. Cause not found; probably the walk off a station needs a moment under load. Not weakened.
- [x] **Passenger places (2026-12-12):** every passenger now gets a stable reserved place while queueing (seats nearest the front door first, 4 priority seats for gertrude, chad and rita; about 50 standing pockets on a grid, 76 places in all against 24 seats before 2), nobody shares a spot, leavers walk out nearest-the-door first with angry ones ahead, and queueing riders are kept (not deleted) so they walk in from the kerb. 8 tests (incl. 90 riders over capacity). NOT DONE: reservations are not replicated (host and client derive them from the same view, a late joiner could differ), the pocket spacing is an estimate never judged by eye, one place stays empty over capacity for a reason not looked into, the "Forty passengers" picture changed and was not re-judged.
- [x] **Road events reach clients (2026-12-12):** warning, hit and avoided counts plus the last kind travel in the scalar message (5 values, still under the 256-byte limit); a client shows the same notice and bounces the body on a pothole; sounds come from the same counters. FOUND AND FIXED: on the real city route (stops 75-135 m apart) the old spacing rule (350 m) meant NO event ever happened; spacing is now 90 m, warning 70/140 m, at least 3 events per shift (tested for 99 seeds). The numbers are guesses, not played. Still host-only: suitcases and the tumbling riders (each machine tumbles its own).
- [x] **Suitcases over the network (2026-12-12):** new message kind `BagState` (46, up to 1000 bytes) carries the whole bag list 20 times a second; clients send `GrabIntent` / `ThrowIntent` (existing kinds) and the host decides; the client sees its hands fill or empty in the list and says so. Tests: wire round trip with damaged and NaN messages, and host plus client over UDP (pick up, throw). NOT DONE: bags are not interpolated on a client (they move at the 20 Hz rate), no landing thud on a client, the carried bag follows the carrier position only.
- [x] The intermittent `Host_And_Client_Share_One_Shift_Over_Udp` failure (3 of about 10 full runs, each time "your own step shows at once") was a frame-timing race in the test (a fixed 0.15 s wait, the step needs a frame); it now polls per frame up to 0.25 s, still less than the 0.3 s round trip, so a really late step still fails. Passed in a re-run of all network tests; not yet seen across several more full runs.
- [x] **Rejoin after a lost link (A02, 2026-12-14):** every client is given a one-use secret when it joins; after a drop the menu offers Rejoin for 5 minutes and the player is back with the same id, name and, if still free, station (also straight into a running shift, and before the host has noticed the drop). Local: EditMode 603/604 (1 skipped), PlayMode 157/157, Windows build, 8-process net smoke clean and with 5 % loss + 60 ms delay + 40 ms jitter. NOT tried by hand or between two computers; the secret is unencrypted, kept in memory only, and lost if the host restarts.
- [x] **A thrown suitcase hits passengers (C02, 2026-12-14):** a free case flying fast and low into someone knocks a standing passenger over (a seated one complains), costs mood, bounces off and is announced; the host decides and a client plays the same fall. Because the message format changed, older builds refuse to join (`NetPlay.WireFormat`). Speed, reach and mood cost are guesses, not played by hand.
- [x] **More district types (G06, 2026-12-15, branch only):** retail park, business park, bus station, depot and woods inside the city; see `TERRIBLE_TRANSIT_ENVIRONMENT_EXPANSION_REPORT.md`. Scenery only, not merged into `main`, art not approved.
