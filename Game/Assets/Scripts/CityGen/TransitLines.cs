using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    /// <summary>The three fixed lines of the network. Chosen on paper and checked on the autopilot; never played.</summary>
    public static class TransitLines
    {
        const int H = 3600;

        public static readonly TransitLine Express = new TransitLine
        {
            Id = "x1", Number = "X1", Kind = TransitLineKind.Express,
            Name = "Downtown Express", Destination = "West Ring",
            Summary = "Short hops through the busy centre. Crowded stops, many corners, a tight timetable.",
            Buses = new[] { "city", "mini" },
            Start = new P2(380, 190), Toward = new P2(380, 290),
            Stops = new[]
            {
                new TransitStop("Embankment", 340.2, 601.7, 10, 5, 9),
                new TransitStop("Old Town", 263.2, 415.9, 10, 5, 9),
                new TransitStop("Old Town Bridge", 380, 644.2, 10, 3, 7),
                new TransitStop("Exchange Square", 383.1, 859.3, 10, 6, 10),
                new TransitStop("Exchange Needle", 516.6, 899, 10, 5, 9),
                new TransitStop("East Ring", 720, 1009.8, 10, 2, 6),
                new TransitStop("Northern Boulevard", 383.1, 1050, 10, 4, 8),
                new TransitStop("City Library", 315.3, 734.4, 10, 4, 8),
                new TransitStop("Republic Square", -2.9, 640.1, 10, 5, 9),
                new TransitStop("High Street", -77.7, 880, 10, 6, 10),
                new TransitStop("West Ring", -383.8, 1050, 10, 0, 0),
            },
            MinLegM = 120, MaxLegM = 900, TurnPenaltyM = 20,
            CruiseMps = 7, TurnDelaySec = 6, DoorsSec = 5, BoardSecPerPassenger = 1.5, LateAfterSec = 45,
            Service = new ServicePattern { FirstSec = 6 * H, LastSec = 22 * H, HeadwaySec = 600, PeakHeadwaySec = 300, Peaks = new[] { (7 * H, 9 * H), (16 * H, 18 * H) } },
            Objectives = new[]
            {
                new ServiceObjective(ObjectiveKind.ServeAllStops, 1),
                new ServiceObjective(ObjectiveKind.OnTimeShare, 0.7),
                new ServiceObjective(ObjectiveKind.PassengersCarried, 25),
            },
        };

        public static readonly TransitLine Suburban = new TransitLine
        {
            Id = "s24", Number = "24", Kind = TransitLineKind.Suburban,
            Name = "Suburban Connection", Destination = "Na Hurce",
            Summary = "Out to the estates and the hills: long quiet sections, few stops, time to drive gently.",
            Buses = new[] { "city", "mini", "regional" },
            Start = new P2(720, 700), Toward = new P2(720, 800),
            Stops = new[]
            {
                new TransitStop("Eastgate", 648.1, 992.1, 10, 2, 4),
                new TransitStop("University", 182.5, 1389.3, 10, 2, 4),
                new TransitStop("Pod Loukami", -353.9, 1650.4, 10, 1, 3),
                new TransitStop("Na Hurce", 20.3, 1902.3, 10, 0, 0),
            },
            // the seed whose path through these stops turns least
            Seed = 2, MinLegM = 350, MaxLegM = 2200, TurnPenaltyM = 150,
            CruiseMps = 9, TurnDelaySec = 3, LateAfterSec = 90, EarlyBeforeSec = 45,
            Service = new ServicePattern { FirstSec = 5 * H + 1800, LastSec = 23 * H, HeadwaySec = 1800, PeakHeadwaySec = 900, Peaks = new[] { (6 * H + 1800, 8 * H + 1800), (15 * H + 1800, 17 * H + 1800) } },
            Objectives = new[]
            {
                new ServiceObjective(ObjectiveKind.ServeAllStops, 1),
                new ServiceObjective(ObjectiveKind.HarshBrakesAtMost, 3),
                new ServiceObjective(ObjectiveKind.TopSpeedAtMostKph, 60),
            },
        };

        public static readonly TransitLine IndustrialNight = new TransitLine
        {
            Id = "n7", Number = "N7", Kind = TransitLineKind.IndustrialNight,
            Name = "Industrial Night Line", Destination = "Freight Yards",
            Summary = "The night run round the works, the yards and the sidings: dark, nearly empty, and not always quiet.",
            Buses = new[] { "city", "mini", "party", "regional" },
            Start = new P2(-345.5, 125), Toward = new P2(-245.5, 125),
            Stops = new[]
            {
                new TransitStop("Works Gate", -88.8, 125, 10, 0, 2),
                new TransitStop("Depot Road", 296.5, 125, 10, 0, 2),
                new TransitStop("Logistics Park", 623, 125, 10, 0, 3),
                new TransitStop("East Sidings", 720, 503.8, 10, 0, 2),
                new TransitStop("Rail Yards", 566.1, -48, 10, 0, 2),
                new TransitStop("Freight Yards", 720, 38.5, 10, 0, 0),
            },
            MinLegM = 200, MaxLegM = 2200, TurnPenaltyM = 60,
            CruiseMps = 8, TurnDelaySec = 3, LateAfterSec = 120, EarlyBeforeSec = 30,
            Service = new ServicePattern { FirstSec = 23 * H, LastSec = 4 * H, HeadwaySec = 3600, PeakHeadwaySec = 3600 },
            Night = true, VisibilityM = 90, HazardIntensity = 0.6, NightIncidents = 2,
            Objectives = new[]
            {
                new ServiceObjective(ObjectiveKind.ServeAllStops, 1),
                new ServiceObjective(ObjectiveKind.OnTimeShare, 0.6),
                new ServiceObjective(ObjectiveKind.TopSpeedAtMostKph, 50),
            },
        };

        public static readonly IReadOnlyList<TransitLine> All = new[] { Express, Suburban, IndustrialNight };

        public static TransitLine ById(string id)
        {
            foreach (var line in All) if (line.Id == id) return line;
            return null;
        }
    }
}
