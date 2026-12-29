# DR-0014: playable English build, all levels open, free driving

Date: 2026-12-18. Status: **DECIDED (owner goal of 2026-12-18); details chosen by an agent, not yet played.**

## Owner goal
A version to play right away, in English: every level (for example the 15th) can be picked straight away with its best result shown, the bus can be driven anywhere in the city, and the player never gets stuck.

## Rules
1. **All 20 levels are open from the start** in a played game. This replaces the "levels unlock in order" part of the E05 acceptance text (DR-0009); rank and garage gates are unchanged. `LevelProgress` keeps the in-order rule as its default, which automated runs use; `AllOpen` switches it off. The campaign counts as complete (free mode) when levels 1 to 20 have all been passed, in any order.
2. Each level keeps its best result in the company save (`levelbest`: passed, time, angry passengers, stars). A damaged entry is ignored; an unknown format version is refused and not overwritten.
3. **Free drive** on the level page: no time limit, drive the city.
4. **Direct start:** picking free drive starts in the driver's seat with a short controls hint that fades. **Changed 2026-12-29 (DR-0025):** a level, a contract or a night shift starts in the depot, where the bus is prepared first. "Try again" on the results card stays direct; "next level" goes through the depot.
5. **Results** offer retry, next level and level select.
   **Days (2026-12-22):** the title offers Continue (day N), New game (asks first when a campaign exists) and a Levels row. Day N is level N, derived as the levels passed in a row plus one (`DayPlan`); no save field was added. New game resets levels, best times and attempts only; cash, rank, buses and cosmetics stay. A pass alone moves the selected level to the next one.
6. **English is the default language** whatever the operating system says. In a played game in any language but Czech, the city's painted words (shop signs, street names, stop boards, posters) are drawn in English (`CityText`); the city is still planned from the Czech names, so layouts do not change.

## Free driving (played game, host or offline)
- The bus drives anywhere the city allows; it never ends up inside anything. Holding the brake at a standstill reverses.
- Stops can be served from any side and in any order; the route is a recommendation shown by an arrow and the minimap.
- "Back to the road" puts the bus on the route at any time. It also happens by itself if the bus cannot move or has been pushing without progress.
- **No network message or wire format changed.** A client sees only the pose and next-stop numbers the host already sends; free-driving extras are host and offline only.

## Smoke run
`-ttSmoke <folder>` in the built game (muted like every `-tt` run, started in a window): menu to level 15, drive, leave the route, hit a building, reverse out, back to the road, pause. It writes numbered screenshots and `smoke.json` and exits 0 only if every step worked. It saves to a company of its own inside the folder.

## Not verified
Unity was not run when this was written: the PlayMode tests and the smoke run have never executed, and the non-English texts added for this change have not been reviewed by a speaker.
