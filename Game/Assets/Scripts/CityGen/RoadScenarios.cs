using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>
    /// The first scenarios over the masterplan's streets (DR-0029). Each starts where the bus stands today (the head of the first
    /// route, facing north) and calls at parts of town; the seed picks the stops and streets. Chosen on paper, never played.
    /// </summary>
    public static class RoadScenarios
    {
        static readonly P2 Start = new P2(0, 0), Ahead = new P2(0, 100);

        public static readonly IReadOnlyList<RouteScenario> All = new[]
        {
            new RouteScenario("old_town", Start, Ahead,
                new RouteCall(new P2(0, 330), 170), new RouteCall(new P2(-280, 300), 160), new RouteCall(new P2(-300, 520), 170),
                new RouteCall(new P2(0, 800), 220), new RouteCall(new P2(420, 850), 220)) { MinLegM = 180, MaxLegM = 1400 },
            new RouteScenario("north_run", Start, Ahead,
                new RouteCall(new P2(0, 450), 200), new RouteCall(new P2(0, 900), 200), new RouteCall(new P2(0, 1250), 220),
                new RouteCall(new P2(300, 1550), 260), new RouteCall(new P2(700, 1250), 260)) { MinLegM = 180, MaxLegM = 1400 },
            new RouteScenario("east_side", Start, Ahead,
                new RouteCall(new P2(100, 300), 180), new RouteCall(new P2(480, 320), 200), new RouteCall(new P2(720, 800), 220),
                new RouteCall(new P2(450, 950), 220), new RouteCall(new P2(100, 1050), 220)) { MinLegM = 180, MaxLegM = 2200 },   // few river and rail crossings here
        };
    }
}
