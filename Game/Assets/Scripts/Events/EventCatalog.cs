using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Events
{
    /// <summary>What the crew has to do to finish an event well. Each one reads real station, bus or passenger state.</summary>
    public enum EventGoal
    {
        SlowDown, Halt, Gentle, CoverDistance,
        FixFuse, FixTyre, CoolEngine,
        StrapLuggage, SettleFares,
        ManStation,
        Radio, Karaoke, Silence, Announce,
        DoorCycle, DoorAir
    }

    /// <summary>What an event does to the bus when its tell is over.</summary>
    public enum EventOnset { None, BlowFuse, FlatTyre, Overheat, LooseLuggage, FareDisputes, Crowd, KaraokeTakeover }

    /// <summary>One event, as data. All numbers are PROVISIONAL (assumed, not tuned by play); all names are provisional (open decision).</summary>
    public sealed class EventSpec
    {
        public int Number;
        public EventDefinition Def;
        public EventGoal Goal;
        public EventOnset Onset;
        /// <summary>SlowDown: speed limit m/s. Gentle: lurch limit m/s2. CoverDistance: metres. Otherwise unused.</summary>
        public float Target;
        /// <summary>Seconds the goal state has to be kept (added up), 0 = it only has to be reached.</summary>
        public float Hold;
        /// <summary>Warning time before the event acts.</summary>
        public float TellSeconds;
        /// <summary>Luggage, tickets or people at 2 players; one more for every three extra players.</summary>
        public int Count;
        public StationId Station;                       // used by ManStation
        /// <summary>Mood change for everyone aboard: per second while unresolved, and once at the end.</summary>
        public float MoodPerSec, MoodFail, MoodSuccess;
        /// <summary>A failed event also throws loose luggage with this acceleration (0 = no jolt).</summary>
        public float FailJoltMps2;

        public const string ResolvedKey = "evt.result.resolved", FailedKey = "evt.result.failed";
        public string Id => Def.Id;
        public string NameKey => "evt." + Id + ".name";
        public string TellKey => "evt." + Id + ".tell";
        public string TellVfxId => Def.TellVfxId;
        public string ActiveVfxId => "vfx.evt." + Id + ".active";
        public string EndVfxId => "vfx.evt." + Id + ".end";
    }

    /// <summary>The 36 events (E04a-E04d). Order = event number.</summary>
    public static class EventCatalog
    {
        public const int Count = 36;

        public static List<EventSpec> All()
        {
            var l = new List<EventSpec>(Count);
            const StationId D = StationId.Driver, N = StationId.Navigator, C = StationId.Conductor, O = StationId.DoorOperator,
                M = StationId.Mechanic, R = StationId.RoofOperator, E = StationId.Entertainer, S = StationId.Supervisor;

            // ---- 1-9 (E04a): the road
            Add(l, "fog_bank", EventGoal.SlowDown, 8f, 12f, D);
            Add(l, "ice_patch", EventGoal.Gentle, 2f, 12f, D, chaos: 0.3f, jolt: 4f);
            Add(l, "duck_crossing", EventGoal.Halt, 0f, 5f, D);
            Add(l, "roadworks", EventGoal.SlowDown, 6f, 14f, D, jolt: 4f);
            Add(l, "school_zone", EventGoal.SlowDown, 7f, 10f, D);
            Add(l, "cobblestones", EventGoal.Gentle, 2.5f, 12f, D, jolt: 4f);
            Add(l, "marching_band", EventGoal.Halt, 0f, 8f, D, perSec: -0.004f);
            Add(l, "speed_camera", EventGoal.SlowDown, 10f, 8f, D);
            Add(l, "tight_connection", EventGoal.CoverDistance, 200f, 0f, D, chaos: 0.3f);

            // ---- 10-18 (E04b): the machine and the roof
            Add(l, "fuse_pop", EventGoal.FixFuse, 0f, 0f, M, EventOnset.BlowFuse);
            Add(l, "nail_strip", EventGoal.FixTyre, 0f, 0f, M, EventOnset.FlatTyre, chaos: 0.3f, also: D);
            Add(l, "radiator_boil", EventGoal.CoolEngine, 0f, 0f, M, EventOnset.Overheat);
            Add(l, "dashboard_sparks", EventGoal.FixFuse, 0f, 0f, M, EventOnset.BlowFuse, perSec: -0.005f, chaos: 0.4f);
            Add(l, "slow_puncture", EventGoal.FixTyre, 0f, 0f, M, EventOnset.FlatTyre, also: D);
            Add(l, "engine_smoke", EventGoal.CoolEngine, 0f, 0f, M, EventOnset.Overheat, perSec: -0.006f, chaos: 0.3f);
            Add(l, "loose_suitcases", EventGoal.StrapLuggage, 0f, 0f, R, EventOnset.LooseLuggage, count: 2, jolt: 4f);
            Add(l, "parcel_rush", EventGoal.StrapLuggage, 0f, 0f, R, EventOnset.LooseLuggage, count: 3, jolt: 4f, chaos: 0.3f);
            Add(l, "gale_warning", EventGoal.StrapLuggage, 0f, 0f, R, EventOnset.LooseLuggage, count: 1, jolt: 6f);

            // ---- 19-27 (E04c): the passengers
            Add(l, "fare_dodgers", EventGoal.SettleFares, 0f, 0f, C, EventOnset.FareDisputes, count: 2);
            Add(l, "coin_shortage", EventGoal.SettleFares, 0f, 0f, C, EventOnset.FareDisputes, count: 3, chaos: 0.3f);
            Add(l, "school_outing", EventGoal.ManStation, 0f, 10f, C, EventOnset.Crowd, count: 3);
            Add(l, "football_fans", EventGoal.ManStation, 0f, 12f, S, EventOnset.Crowd, count: 4, chaos: 0.5f);
            Add(l, "karaoke_hijack", EventGoal.Silence, 0f, 6f, E, EventOnset.KaraokeTakeover, perSec: -0.008f);
            Add(l, "crying_baby", EventGoal.Radio, 0f, 10f, E, perSec: -0.006f);
            Add(l, "singalong_demand", EventGoal.Karaoke, 0f, 8f, E);
            Add(l, "lost_tourists", EventGoal.Announce, 0f, 0f, E);
            Add(l, "rumour_panic", EventGoal.Announce, 0f, 0f, E, perSec: -0.008f, chaos: 0.4f);

            // ---- 28-36 (E04d): the odd ones
            Add(l, "upside_down_map", EventGoal.ManStation, 0f, 10f, N);
            Add(l, "closed_street", EventGoal.ManStation, 0f, 12f, N, chaos: 0.3f);
            Add(l, "inspector_visit", EventGoal.ManStation, 0f, 12f, S);
            Add(l, "seat_feud", EventGoal.ManStation, 0f, 10f, S, perSec: -0.006f);
            Add(l, "sticky_door", EventGoal.DoorCycle, 0f, 0f, O, also: D);
            Add(l, "stuffy_cabin", EventGoal.DoorAir, 0f, 6f, O, also: D, perSec: -0.005f);
            Add(l, "wasp_aboard", EventGoal.DoorAir, 0f, 4f, O, also: D, chaos: 0.3f, perSec: -0.008f);
            Add(l, "runaway_umbrella", EventGoal.DoorCycle, 0f, 0f, O, also: D);
            Add(l, "street_parade", EventGoal.SlowDown, 5f, 15f, D, chaos: 0.6f, perSec: -0.003f);
            return l;
        }

        public static List<EventDefinition> Definitions(IReadOnlyList<EventSpec> specs)
        {
            var l = new List<EventDefinition>(specs.Count); foreach (var s in specs) l.Add(s.Def); return l;
        }

        static void Add(List<EventSpec> list, string id, EventGoal goal, float target, float hold, StationId station,
            EventOnset onset = EventOnset.None, int count = 0, float perSec = 0f, float chaos = 0f, float jolt = 0f, StationId? also = null)
        {
            const float tell = 5f;
            // the window always leaves room for the tell, the goal itself, and time to get to the station and act
            float work = goal == EventGoal.CoverDistance ? target / 8f : hold;
            float durMin = tell + work + 20f;
            var stations = also.HasValue ? new[] { station.ToString(), also.Value.ToString() } : new[] { station.ToString() };
            list.Add(new EventSpec
            {
                Number = list.Count + 1, Goal = goal, Onset = onset, Target = target, Hold = hold, TellSeconds = tell, Count = count, Station = station,
                MoodPerSec = perSec, MoodFail = chaos > 0f ? -0.15f : -0.1f, MoodSuccess = 0.05f, FailJoltMps2 = jolt,
                Def = new EventDefinition
                {
                    Id = id, Weight = chaos > 0f ? 2 : 3, CooldownSeconds = 180f, MinPlayers = 2, MaxPlayers = 8, MinStage = 1, MinChaos = chaos,
                    DurationMin = durMin, DurationMax = durMin + 15f, BudgetCost = chaos > 0f ? 1.5f : 1f, CanOverlap = true,
                    TellVfxId = "vfx.evt." + id + ".tell", RequiredStations = stations
                }
            });
        }
    }
}
