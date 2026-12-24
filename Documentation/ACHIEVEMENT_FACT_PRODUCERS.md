# Achievement facts without a producer (E08)

Status: static scan, 2026-12-24. Tool: `python Tools/Validation/check_achievement_facts.py` (part of `run_all.py`).

A fact is **produced** when game code calls `.Set(FactId.X, ...)` on a `FactBatch` outside tests (today: `Achievements/AchievementCareer.cs` and `Game/DemoGameAchievements.cs`).

MEASURED (script output): 32 facts, 30 produced, 2 unsourced.

| Unsourced fact | Achievements that cannot unlock in the game until it is produced |
|---|---|
| `UpgradesBought` | `first_upgrade`, `upgrades_10` |
| `VipDelivered` | `vip_first`, `vip_25` |

These four achievements unlock correctly in the engine-free tests (the test feeds the fact directly) but no game code reports the fact, so a player cannot get them today.

The gate: a fact that is unsourced and not in `Tools/Validation/achievement_facts_unsourced.txt` fails `run_all.py`. When a producer is added, delete the fact's line from that file (the script prints a note until you do).

Not covered: the scan proves a `Set` call exists, not that it is reached at run time or that the value is right (for example `Career.PassengerDelivered` needs the shift to report delivered types). That needs a Unity play run.
