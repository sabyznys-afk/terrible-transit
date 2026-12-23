# F05 accessibility notes (no Unity, no human)

Companion to ACCESSIBILITY_VERIFICATION.md (not edited). All results MEASURED by .NET tests / a Python script in this pass; Unity was not run, no human test was done.

Run: `dotnet test Tests/Access.DotNet/Access.Tests.csproj` (26 passed, 0 failed: 13 new in AccessibilityF05Tests, 7 KeyBindingsTests, 6 SubtitleCaptionsTests, all run on a UnityEngine shim) and `python Tools/Validation/check_accessibility_static.py` (0 flash sites, 455 key/language pairs, 0 problems; also in run_all.py).

| ID | Check | Result | How verified |
|----|-------|--------|--------------|
| A04 | Every KeyBindings action has a Controls label key in all 8 tables, same placeholders; every action accepts a new primary key and a pad-slot key | PASS (logic, not UI) | A04_Every_Action_Has_A_Controls_Label..., A04_A05_Every_Action_Primary_Slot_Is_Rebindable... The Controls page UI itself NOT CHECKED (Unity) |
| A04/A05 | Conflicts detected with owner, refused bind changes nothing (all overlapping action pairs tried, >200) | PASS | A04_Conflicts_Are_Detected... |
| A05 | Hand-edited save with a conflict falls back to defaults; defaults have no conflict and no action is unbound; menu keys cannot be emptied, reserved keys refused | PASS | A05_* tests, KeyBindingsTests (run in dotnet). KeyRemapTests/PadControlsTests need GameSettings/PlayerAxes and still run only in Unity: NOT RUN |
| A07 | Every [[token]] in all 8 tables is a known action/group and expands | PASS | A07_Every_Key_Token... |
| A08 | Every GameSound is captioned or in the deliberate-silent list (UiClick, Footstep); all caption keys used in code (18) exist in all 8 tables, same placeholders, <= 60 chars; cs differs from en; every mapped sound renders a caption in every language | PASS (data and logic) | A08_* tests, check_accessibility_static.py. Caption display on screen and wiring (DemoGame Audio.Sounded) NOT CHECKED at runtime. Tables for these keys are real translations by the table author, not English placeholders; fr/de/es/pt-BR/zh-Hans/ru remain unreviewed machine translations (A14) |
| A09 | no voice lines | N/A | unchanged |
| A10 | UiScales = {1, 1.1, 1.2}: default 100 percent, never below 1, increasing, <= 1.5; label in all 8 tables | PASS for the data | A10 test. That every page fits at each scale NOT CHECKED (Unity) |
| A11/A18 | Steady camera, camera mode, captions, stick swap, invert look: labelled in all 8 tables, default off | PASS for labels/defaults | A11_A18 test. Comfort needs a person |
| A12 | Caption length bound only (<= 60 chars) | PARTIAL | rest NOT CHECKED (Unity) |
| A16 | Static scan of non-test C# for periodic flash/blink (sine/PingPong of Time into intensity/colour/alpha, enabled toggling, flash/strobe names): 0 hits | PARTIAL: code scan clean; shaders, particles, animation clips, scenes NOT scanned; visual check NOT CHECKED | check_accessibility_static.py (self-test passes) |
| A15 | Colour-blind mode / not colour alone | NOT CHECKED, NOT MET: there is no colour-blind setting or palette switch in the game; implementing it is a design task (needs HUD audit) |
| A11 reduced motion | Only SteadyCamera (camera lag off, suspension scale 0.35 vs 1); no separate screen-shake/reduced-motion toggle | NOT MET (setting exists for camera only) |
| Hold vs toggle | No hold-or-toggle option for any input; would be in KeyboardGamepadInput.cs which this task must not touch | NOT MET, not implemented |
| A01-A03, A06, A13, A14, A17, A19 | need Unity PlayMode, a real pad/Deck, or native speakers | NOT CHECKED |

Redo in Unity: EditMode (new AccessibilityF05Tests.cs, KeyBindingsTests, KeyRemapTests, PadControlsTests, SubtitleCaptionsTests) and the PlayMode access/overflow tests.
