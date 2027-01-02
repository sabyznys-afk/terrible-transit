using System;
using System.Collections.Generic;

namespace TerribleTransit.CityGen
{
    public enum TransitLineKind { Express, Suburban, IndustrialNight }
    public enum DemandLevel { Low, Medium, High }
    public enum ObjectiveKind { ServeAllStops, OnTimeShare, PassengersCarried, HarshBrakesAtMost, TopSpeedAtMostKph }

    /// <summary>One call of a line: where the planner looks for the stop (a small circle pins it to one place), what it is called, and how many wait there.</summary>
    public sealed class TransitStop
    {
        public readonly string Name;
        public readonly P2 Near;
        public readonly double RadiusM;
        /// <summary>People waiting when a service starts, before any crowd event. Ignored at the terminus.</summary>
        public readonly int MinWaiting, MaxWaiting;

        public TransitStop(string name, double x, double z, double radiusM, int minWaiting, int maxWaiting)
        {
            Name = name; Near = new P2(x, z); RadiusM = radiusM; MinWaiting = minWaiting; MaxWaiting = maxWaiting;
        }

        public double MeanWaiting => (MinWaiting + MaxWaiting) * 0.5;
        public DemandLevel Demand => MeanWaiting >= 6 ? DemandLevel.High : MeanWaiting >= 3 ? DemandLevel.Medium : DemandLevel.Low;
    }

    public readonly struct ServiceObjective
    {
        public readonly ObjectiveKind Kind;
        /// <summary>A share 0..1, a count or km/h, by the kind.</summary>
        public readonly double Target;
        public ServiceObjective(ObjectiveKind kind, double target) { Kind = kind; Target = target; }
        public string Key => "transit.objective." + Kind.ToString().ToLowerInvariant();
    }

    /// <summary>When the line runs. Times are seconds of the day; a last departure before the first one runs past midnight.</summary>
    public sealed class ServicePattern
    {
        public int FirstSec, LastSec, HeadwaySec, PeakHeadwaySec;
        /// <summary>Half-open spans of the day that run at the peak headway.</summary>
        public (int From, int To)[] Peaks = new (int, int)[0];

        public bool IsPeak(int sec)
        {
            sec %= 86400;
            foreach (var (from, to) in Peaks) if (sec >= from && sec < to) return true;
            return false;
        }

        /// <summary>Every departure from the first stop, in order; seconds past the first day's midnight go on counting.</summary>
        public List<int> Departures()
        {
            var list = new List<int>();
            int last = LastSec < FirstSec ? LastSec + 86400 : LastSec;
            for (int at = FirstSec; at <= last; at += Math.Max(60, IsPeak(at) ? PeakHeadwaySec : HeadwaySec)) list.Add(at);
            return list;
        }

        /// <summary>The first departure at or after a time of day, or the first of the next day.</summary>
        public int NextDeparture(int sec)
        {
            var all = Departures();
            // a service that runs past midnight is still running in the small hours
            foreach (int d in all) if (d >= 86400 && d - 86400 >= sec) return d - 86400;
            foreach (int d in all) if (d >= sec) return d % 86400;
            return all[0];
        }
    }

    /// <summary>
    /// A fixed line of the network. Unlike a generated scenario (<see cref="RoadScenarios"/>) it is the same streets every
    /// time: it has its own seed and is planned once for the most awkward bus allowed on it. All numbers are PROVISIONAL
    /// design values, not measured or playtested.
    /// </summary>
    public sealed class TransitLine
    {
        public string Id, Number;
        /// <summary>English texts; <see cref="NameKey"/> and <see cref="DestinationKey"/> are where translations go.</summary>
        public string Name, Destination, Summary;
        public TransitLineKind Kind;
        public IReadOnlyList<TransitStop> Stops;
        /// <summary>Depot bus ids that may drive the line.</summary>
        public IReadOnlyList<string> Buses;
        public int Seed = 1;
        /// <summary>Where the bus stands at the start and a point ahead of it. Not on the first road: a bus cannot turn off it
        /// without a wheel on its raised pavement.</summary>
        public P2 Start, Toward;
        public double MinLegM = 180, MaxLegM = 900, TurnPenaltyM = 60;
        // ---- timetable assumptions (not measured) ----
        public double CruiseMps = 8, AccelMps2 = 1.0, BrakeMps2 = 1.2;
        /// <summary>Time lost at each turn of the route.</summary>
        public double TurnDelaySec = 4;
        public double DoorsSec = 6, BoardSecPerPassenger = 2;
        /// <summary>Seconds after the due time that still count as on time, and before it that count as early.</summary>
        public double LateAfterSec = 60, EarlyBeforeSec = 60;
        public ServicePattern Service;
        public IReadOnlyList<ServiceObjective> Objectives;
        /// <summary>Night service: the game's night look and rules apply, and the sight distance below.</summary>
        public bool Night;
        /// <summary>How far the driver should see, metres (fog distance). Zero: the sky decides.</summary>
        public double VisibilityM;
        /// <summary>Road events strength 0..1 (the shift events' intensity); negative keeps the usual road.</summary>
        public double HazardIntensity = -1;
        /// <summary>Cabin incidents of the night kind expected in one service.</summary>
        public int NightIncidents;

        public string NameKey => "transit.line." + Id + ".name";
        public string DestinationKey => "transit.line." + Id + ".destination";

        public bool Allows(string busId)
        {
            foreach (var b in Buses) if (b == busId) return true;
            return false;
        }

        public RouteScenario Scenario()
        {
            var calls = new RouteCall[Stops.Count];
            for (int i = 0; i < calls.Length; i++) calls[i] = new RouteCall(Stops[i].Near, Stops[i].RadiusM);
            return new RouteScenario("line_" + Id, Start, Toward, calls) { MinLegM = MinLegM, MaxLegM = MaxLegM };
        }
    }
}
