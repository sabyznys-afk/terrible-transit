# Next actions, in order

## Critical
1. Read the EditMode result for 6d150d8; fix failures.
2. Merge QO-roads (done, not merged); then make RoadPlanner enforce SweptPath.Passes or the lane rule. Acceptance: a bus footprint (all five types) may not touch a kerb, opposing lane or building; RoadPlanner must use the swept-path result.
3. Build (Tools/Build/owner_playtest.ps1), run -ttSmoke, -ttShowcase, -ttRagdollDemo; look at the pictures. Check pink materials, broken windows, mirrors, bus reversing.
4. Full PlayMode, `python Tools/Validation/run_all.py --tier full --jobs 2`, perf (Tools/Build/perf_matrix.ps1, compare p50 triangles, before-build 241c0b7f).

## Not started (owner's "Quality Integration V2")
- Activities 18 wheelchair boarding, 19 passenger assistance, 20 emergency evacuation (check EX-passengers / expansion branches first for existing wheelchair code).
- In-world interaction for physical jobs (today all 17 are text panels).
- Traffic on the whole road network: connected streets, junctions, cross traffic, turning, free roam away from the route street.
- Glass: repair cost and persistence check across shifts, fragment bounce, PlayMode tests, in-game captures.
- Krea textures: confirm each tt_* file is used; normal/roughness maps.
- Independent code review of 3c6780c..6d150d8.
- Finish ZIP, clean-folder launch test, SHA-256, report.

## Needs the owner
- Playing the build; two-PC co-op test; approval before any merge to main.
