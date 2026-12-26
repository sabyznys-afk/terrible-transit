# DR-0018: upgrade and VIP achievements count in a normal game

Date: 2026-12-26. Status: accepted (owner directive, "ensure achievements unlock through actual player actions").

- `FactId.UpgradesBought` and `FactId.VipDelivered` are reported without `DemoGame.ExtraAchievementFacts`. This replaces the "only with the switch on" sentences in DR-0016 and DR-0017.
- An upgrade is reported at the purchase (and again with each judged shift), so `first_upgrade` no longer waits for the next shift.
- VIPs are counted into the saved career on every leg, judged shift, failed level and client receipt, switch or not.
- The other later facts in DR-0011 stay behind the switch.

Evidence: `AchievementWiringPlayModeTests` (purchase and VIP delivery through the game, switch off). Not seen by a person in play.

Known limit: a level abandoned on quit and then resumed can count its VIPs twice towards `vip_25` (the same holds for the other career totals).
