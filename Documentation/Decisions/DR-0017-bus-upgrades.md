# DR-0017: bus upgrades in the garage

Status: **PROPOSAL, awaiting owner confirmation.** Added 2026-12-25 after the owner asked for the missing game mechanics. Every number is PROVISIONAL and nothing has been played.

## Decision
- Four upgrades, three levels each, bought in order from the company wallet and kept in the garage save. They count for every bus the company drives or hosts.

| Upgrade | Per level | Level 1 / 2 / 3 price | Rank needed |
|---|---|---|---|
| Tyres | tyre wear -15 % | 400 / 900 / 1800 | 1 / 2 / 4 |
| Cooling | engine heating -10 % | same | same |
| Fuel system | fuel burnt -12 % | same | same |
| Door motor | door travel time -12 % | same | same |

- Page: Garage > Upgrades, shown when the shop is open.
- The host's garage decides how the shared bus behaves. A connected player's upgrades apply when that player hosts. No wire change.
- The achievements `first_upgrade` and `upgrades_10` get their source (with `ExtraAchievementFacts` on, as for the other company facts). They unlock at the end of the next shift, not at the purchase.

## Compatibility
A save with an upgrade in it is not readable by an earlier build (unknown items refuse the garage save). Nothing has been released.

## Evidence
`BusUpgradeTests`, `UpgradeFactorTests`, `BusUpgradeShiftTests`, the menu flow tests, outside Unity. The page and the purchase in `DemoGame` compile and have not run. New strings in six languages besides English and Czech were not reviewed by a speaker.
