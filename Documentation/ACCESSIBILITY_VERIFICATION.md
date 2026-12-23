# Accessibility verification (J15, with F07 inputs)

Run 2026-12-22 by an agent without Unity. Checklist source: Documentation/ACCESSIBILITY_CHECKLIST.md (A01-A19).
Status: PASS (how checked) / FAIL / NOT CHECKED (needs Unity run, a person, or the Deck). The human Deck test H-6 has NOT been done and is not claimed.
All results are MEASURED by static scripts or .NET tests unless marked MODEL. Unity EditMode/PlayMode tests were NOT run in this pass.

## Measured in this pass
- `python Tools/Validation/check_font_sizes.py` (screen-space legibility, 1280x800 = canvas reference, scale 1): 51 size sites in 237 files, smallest 11 px, 0 offenders under the 9 px floor, 0 unresolved (runtime-indexed token lookups are bounded by the smallest token, 12; ternaries by the smaller branch). Self-test passes. Runs in about 1 s and is already in Tools/Validation/run_all.py. The F03 layout-rect checks (HudLegibility, 14 px body floor, safe area, plate fit) are in Tests/UiHud.DotNet: 33 passed, 0 failed.
- Not covered: world-space TextMesh text (5 sites: CrewFigures, DemoGameWardrobe, DepotController, DepotHall, PassengerCrowd), fallback glyphs for cs/ru/zh, rendered look. Needs the Deck.
- Compile check: 54 assemblies ok, 0 failed.

## Checklist
| ID | Item | Result | How |
|----|------|--------|-----|
| A01 | Menus by pad alone | NOT CHECKED | Unity PlayMode test exists, not run here |
| A02 | Address typed by pad | NOT CHECKED | Unity test exists, not run |
| A03 | Name typed by pad | NOT CHECKED | Unity test exists, not run |
| A04 | Station/seat/etc. rebindable | NOT CHECKED | Unity tests, not run. Static: every action is in KeyBindings.Actions (PadControlsTests, written not run) |
| A05 | Walk/drive/menu rebinding, no lock-out | NOT CHECKED | Unity tests, not run |
| A06 | Pad button assignable | NOT CHECKED | injected-button test not run; real pad needs a person |
| A07 | Key help follows bindings | NOT CHECKED | Unity test not run |
| A08 | Sound captions | NOT CHECKED | Unity test not run |
| A09 | Voice subtitles | N/A | no voice lines |
| A10 | Interface scale fits | NOT CHECKED | Unity PlayMode test, not run |
| A11 | Steady camera / view | NOT CHECKED | comfort needs a person |
| A12 | No cut-off text per language | NOT CHECKED | Unity test not run; F03 HUD part PASSES statically (UiHud.DotNet, 33 passed) |
| A13 | Chinese/Russian glyphs | NOT CHECKED | needs eyes on the Deck/PC |
| A14 | Translations correct | NOT CHECKED | native speaker |
| A15 | Not colour alone | NOT CHECKED | not audited |
| A16 | No strong flashing | NOT CHECKED | not audited |
| A17 | Readable on a Steam Deck | PARTIAL: font floor PASS (script above, MEASURED); on-device NOT CHECKED (H-6) | |
| A18 | Stick swap / invert | NOT CHECKED | Unity tests not run |
| A19 | Back-to-road pad button | NOT CHECKED | needs an XInput pad/Deck |
| F07 | Smallest font >= 9 px at 1280x800 (screen space) | PASS | check_font_sizes.py, smallest 11 px |
| F07b | Controller completeness | PASS for the table below (static, PadControlsTests not yet run), 6 documented GAPS | |

J15 acceptance (100 percent pass or waiver) is therefore NOT met: most items are NOT CHECKED until a Unity run and a person/Deck pass happen.

## Pad coverage per action (default map, legacy Input Manager)
Pad buttons: 0 A, 1 B, 2 X, 3 Y, 4 LB, 5 RB, 6 Back, 7 Start, 8 L-stick click, 9 R-stick click, D-pad down (pseudo button 19).
- With a pad button: station action X, second action Y, seat/interact A, grab B, throw L-click, view R-click, climb LB, next station RB, back to road D-pad down. Menu: A/B/Start/Back fixed.
- NEW (this task): LB = shift down, RB = shift up, only while seated as driver with the manual gearbox active. In that moment RB no longer means next station and LB no longer climbs (PadGearShift in Game/KeyboardGamepadInput.cs; DemoGame passes `BumpersShiftGears`). Leaving the wheel or turning the box off gives them back. The shift buttons are context-only and not in the rebind map, so default-map conflict checks are unchanged. A keyboard key bound to next station (Tab) still works at the wheel. While at the wheel the pad has no way to change station by RB; B/menu or leaving the seat (A) does.
- Analogue: walk, steer, throttle, brake on the left stick (keyboard keys are the alternative).
- No clutch pad button: lever mode has no clutch pedal.
- Station buttons 1-8: RB cycles stations (except at a manual-box wheel, see above).
- Restart: via the menu entry, keyboard R is a confirmed double press.
- GAPS (no default pad button, every free button is taken; need a design decision such as D-pad pseudo-keys or a chord): PA, genre, rest call, help, ping, emote. Recorded in `PadCoverage.NoDefaultPadButton` and enforced by a test.
- Not changed: the new Input System service (InputSystemInputService) already maps bumpers to shift, clutch to D-pad down.
