# Achievement facts without a producer (E08)

Status: 2026-12-26. Tool: `python Tools/Validation/check_achievement_facts.py` (part of `run_all.py`).

A fact is **produced** when game code calls `.Set(FactId.X, ...)` on a `FactBatch` outside tests (today: `Achievements/AchievementCareer.cs` and `Game/DemoGameAchievements.cs`).

MEASURED (script output): 32 facts, 32 produced, 0 unsourced.

`UpgradesBought` and `VipDelivered` are reported in a normal game (DR-0018) and covered by PlayMode tests that buy an upgrade and carry the VIP to the end of the line.

The gate: a fact that is unsourced and not in `Tools/Validation/achievement_facts_unsourced.txt` fails `run_all.py`.

Not covered: the scan proves a `Set` call exists, not that it is reached at run time. The facts behind `-achievementFacts` (DR-0011) are still off by default, so their achievements cannot unlock in a normal game.
