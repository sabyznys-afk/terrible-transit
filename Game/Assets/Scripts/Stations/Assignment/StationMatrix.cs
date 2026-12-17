using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations
{
    /// <summary>
    /// C05 / F-039: which stations one player holds at each crew size (the "matrix"), as data. Pure C#, no UnityEngine.
    /// The "Master 5.3" matrix named by the task does not exist in the bible (BUS_INTERIOR_AND_8_PLAYER_LAYOUT.md section 1),
    /// so this table is DERIVED and PROVISIONAL: see Documentation/Decisions/DR-0013-station-matrix.md for the rules and the reasoning.
    /// A group is the set of stations ONE player holds (1 or 2 stations). A station in no group runs on Clunky Auto (60 percent).
    /// Groups are listed most important first; that order is the fallback when a player's preferred station is already taken.
    /// </summary>
    public static class StationMatrix
    {
        public const int MinCrew = 1, MaxCrew = 8, SupportedMinCrew = 2, MaxHats = 2;

        /// <summary>Stations in bus order, front to back (BUS_INTERIOR_AND_8_PLAYER_LAYOUT.md section 6, z 6.x down to -6.55). Two stations may share a player only when they are neighbours here.</summary>
        public static readonly StationId[] BusOrder =
        {
            StationId.Driver, StationId.Navigator, StationId.Conductor, StationId.Entertainer,
            StationId.DoorOperator, StationId.RoofOperator, StationId.Supervisor, StationId.Mechanic,
        };

        const StationId D = StationId.Driver, N = StationId.Navigator, C = StationId.Conductor, E = StationId.Entertainer,
            O = StationId.DoorOperator, R = StationId.RoofOperator, S = StationId.Supervisor, M = StationId.Mechanic;

        static StationId[] G(params StationId[] s) => s;

        // Index = crew size. Index 0 unused.
        static readonly StationId[][][] Table =
        {
            null,
            /* 1 (transitional only: a host alone in the lobby) */ new[] { G(D, N) },
            /* 2 */ new[] { G(D, N), G(O, R) },
            /* 3 */ new[] { G(D), G(O, R), G(S, M) },
            /* 4 */ new[] { G(D), G(N, C), G(E, O), G(S, M) },
            /* 5 */ new[] { G(D), G(N, C), G(E, O), G(R, S), G(M) },
            /* 6 */ new[] { G(D), G(N, C), G(O), G(E), G(R, S), G(M) },
            /* 7 */ new[] { G(D), G(N), G(C), G(O), G(E), G(R, S), G(M) },
            /* 8 */ new[] { G(D), G(N), G(C), G(O), G(E), G(R), G(S), G(M) },
        };

        public static bool IsSupportedCrew(int crew) => crew >= MinCrew && crew <= MaxCrew;

        /// <summary>The hat groups for this crew size, most important first. Throws only on a size outside 1..8 (programmer error).</summary>
        public static IReadOnlyList<StationId[]> Groups(int crew)
        {
            if (!IsSupportedCrew(crew)) throw new ArgumentOutOfRangeException(nameof(crew));
            return Table[crew];
        }

        /// <summary>Stations nobody holds at this crew size (they run on Clunky Auto).</summary>
        public static IReadOnlyList<StationId> ClunkyAuto(int crew)
        {
            var held = new HashSet<StationId>();
            foreach (var g in Groups(crew)) foreach (var s in g) held.Add(s);
            var list = new List<StationId>();
            foreach (var s in BusOrder) if (!held.Contains(s)) list.Add(s);
            return list;
        }

        public static int CoveredStations(int crew) => BusOrder.Length - ClunkyAuto(crew).Count;

        /// <summary>True when the two stations may be held by one player: neighbours in bus order.</summary>
        public static bool IsLegalPair(StationId a, StationId b)
        {
            int i = Array.IndexOf(BusOrder, a), j = Array.IndexOf(BusOrder, b);
            return i >= 0 && j >= 0 && Math.Abs(i - j) == 1;
        }

        /// <summary>Index of the group holding the station at this crew size, or -1 when it runs on Clunky Auto.</summary>
        public static int GroupIndexOf(int crew, StationId station)
        {
            var groups = Groups(crew);
            for (int i = 0; i < groups.Count; i++) if (Array.IndexOf(groups[i], station) >= 0) return i;
            return -1;
        }
    }
}
