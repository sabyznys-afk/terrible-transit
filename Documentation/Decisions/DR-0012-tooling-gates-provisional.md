# DR-0012: gates and candidates added under DR-0010 (all PROVISIONAL)

Status: **Delegated, recorded 2026-12-17.** Everything below is the agent's choice under DR-0010 and can be changed by the owner.

## What was added
- **Save kill test (E06):** `Tests/Save.DotNet` kills a child process that writes the company save, 200 times. It found two real bugs in `CompanySaveStore` (a gap with no primary file on Windows, a half-written backup that pushed out a good one); both are fixed with a replacing rename. Unity's netstandard 2.1 has no `File.Move(a, b, overwrite)`, so the store looks it up by reflection and falls back to `File.Replace` there. That fallback keeps the old Windows gap and is unproven in Unity. Process kill only: no power-loss test.
- **Save fixtures (J09):** `check_save_fixtures.py`. Only format version 1 exists, so migration of a real older file is not proven.
- **Test support (J02):** `TerribleTransit.TestSupport` (editor only) used by five lanes. The count proves wiring, not test quality.
- **Performance gate (J05):** `perf_gate.py` with a PROVISIONAL baseline (10 percent limit, one machine, hand-copied from Reports/perf_demo.md). The real flight runs only on the self-hosted runner, which does not exist yet.
- **Font sizes (F07):** static check of screen-space text at 1280x800. World-space text, per-language fallback glyphs and the Deck H-6 check need a person.
- **Soak (B08):** PlayMode test and report checker. Not run; exit 2 from the checker means "not run", never a pass.
- **Audio (H02, H04):** 231 action ids, 263 procedural candidate WAVs (CC0 not asserted), coverage script. Every file is "awaiting owner approval"; nobody has listened. 208 of 231 ids have no emitter in the game. The candidates are NOT played by the game: they sit in a plain Assets folder that is not loadable at run time, and wiring them needs Resources or a serialized bank plus a candidate flag (off by default). Left for a Unity session.
- **Content validation (J11):** events, garage, achievements, vfx and sound id checks. The five `economy.item.bus.*` keys were added to all tables (names are provisional, languages other than en and cs are my own translation, unreviewed).
- **Asset naming lint:** folders ending in `~` are skipped, as Unity ignores them (the committed UI baselines made the lint fail).
