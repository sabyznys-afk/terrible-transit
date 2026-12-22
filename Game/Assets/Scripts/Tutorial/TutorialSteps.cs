using System;
using TerribleTransit.Contracts;
using System.Collections.Generic;

namespace TerribleTransit.Tutorial
{
    /// <summary>What the game reports to the tutorial. The game (not this assembly) decides when each one happens.</summary>
    public enum TutorialEvent
    {
        Acknowledged,          // the player pressed "next" / confirm
        Moved,                 // amount = metres walked
        StationEntered,        // the station argument says which
        Drove,                 // amount = metres driven
        StoppedAtStop,
        RoutePlotted,          // navigator
        FareTaken,             // conductor
        DoorOpened,            // door operator
        DoorClosed,
        RepairDone,            // mechanic
        LuggageSecured,        // roof operator
        PassengersEntertained, // entertainer
        OrdersChecked,         // supervisor
        Shifted                // driver changed gear in a manual gearbox (appended: earlier values keep their numbers)
    }

    /// <summary>
    /// One tutorial step. Every number is PROVISIONAL (no design source): Target is how much of the trigger event is
    /// needed, DwellSeconds is the least time the prompt stays up so it can be read, ExpectedSeconds is a design guess
    /// for a first time player, used only to keep the plan inside the 10 minute budget.
    /// </summary>
    public sealed class TutorialStep
    {
        public string Id { get; }
        /// <summary>Station this step belongs to; null for steps every player does.</summary>
        public StationId? Station { get; }
        public TutorialEvent Trigger { get; }
        public double Target { get; }
        public double DwellSeconds { get; }
        public double ExpectedSeconds { get; }
        /// <summary>The step only makes sense with a manual gearbox; a plan for an automatic bus leaves it out.</summary>
        public bool RequiresManual { get; }
        /// <summary>Localisation key of the prompt text.</summary>
        public string PromptKey => "tutorial.step." + Id;

        public TutorialStep(string id, StationId? station, TutorialEvent trigger, double target, double dwell, double expected, bool requiresManual = false)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("id", nameof(id));
            if (target <= 0 || dwell < 0 || expected < dwell) throw new ArgumentException("bad step numbers for " + id);
            Id = id; Station = station; Trigger = trigger; Target = target; DwellSeconds = dwell; ExpectedSeconds = expected; RequiresManual = requiresManual;
        }
    }

    /// <summary>Localisation keys of the tutorial's own UI (the step prompts come from <see cref="TutorialStep.PromptKey"/>).</summary>
    public static class TutorialKeys
    {
        public const string Skip = "tutorial.skip";
        public const string Replay = "tutorial.replay";
        public const string Progress = "tutorial.progress"; // {0} = step number, {1} = step count
        public const string Done = "tutorial.done";
        public const string SkippedNote = "tutorial.skipped";
        /// <summary>The line on the prompt card that says how to skip (it names a fixed key, not a binding).</summary>
        public const string SkipHint = "tutorial.skip.hint";
        /// <summary>The fixed key that skips a running tutorial (not remappable; pad players use Menu, Tutorial, Skip).</summary>
        public const string SkipKeyName = "F1";
    }

    /// <summary>The step catalogue: shared basics, basic driving, one short block per station, and a finish.</summary>
    public static class TutorialSteps
    {
        static TutorialStep S(string id, StationId? st, TutorialEvent ev, double target, double dwell, double expected, bool manual = false)
            => new TutorialStep(id, st, ev, target, dwell, expected, manual);

        static readonly StationId? Dr = StationId.Driver;
        static readonly StationId? Na = StationId.Navigator;
        static readonly StationId? Co = StationId.Conductor;
        static readonly StationId? Do = StationId.DoorOperator;
        static readonly StationId? Me = StationId.Mechanic;
        static readonly StationId? Ro = StationId.RoofOperator;
        static readonly StationId? En = StationId.Entertainer;
        static readonly StationId? Su = StationId.Supervisor;

        /// <summary>Every step, in order, for one player who learns every station (the 1 player run). PROVISIONAL numbers.</summary>
        public static readonly IReadOnlyList<TutorialStep> All = new[]
        {
            S("welcome",     null, TutorialEvent.Acknowledged,          1,   3, 15),
            S("walk",        null, TutorialEvent.Moved,                 5,   2, 20),
            S("driver_seat", Dr,   TutorialEvent.StationEntered,        1,   2, 15),
            S("drive",       Dr,   TutorialEvent.Drove,                 150, 2, 45),
            S("drive_gears", Dr,   TutorialEvent.Shifted,               2,   2, 30, true),
            S("stop",        Dr,   TutorialEvent.StoppedAtStop,         1,   2, 30),
            S("nav_seat",    Na,   TutorialEvent.StationEntered,        1,   2, 15),
            S("nav_route",   Na,   TutorialEvent.RoutePlotted,          1,   2, 25),
            S("cond_seat",   Co,   TutorialEvent.StationEntered,        1,   2, 15),
            S("cond_fare",   Co,   TutorialEvent.FareTaken,             1,   2, 25),
            S("door_seat",   Do,   TutorialEvent.StationEntered,        1,   2, 15),
            S("door_open",   Do,   TutorialEvent.DoorOpened,            1,   2, 15),
            S("door_close",  Do,   TutorialEvent.DoorClosed,            1,   2, 15),
            S("mech_seat",   Me,   TutorialEvent.StationEntered,        1,   2, 15),
            S("mech_repair", Me,   TutorialEvent.RepairDone,            1,   2, 30),
            S("roof_seat",   Ro,   TutorialEvent.StationEntered,        1,   2, 15),
            S("roof_secure", Ro,   TutorialEvent.LuggageSecured,        1,   2, 25),
            S("ent_seat",    En,   TutorialEvent.StationEntered,        1,   2, 15),
            S("ent_cheer",   En,   TutorialEvent.PassengersEntertained, 1,   2, 20),
            S("sup_seat",    Su,   TutorialEvent.StationEntered,        1,   2, 15),
            S("sup_orders",  Su,   TutorialEvent.OrdersChecked,         1,   2, 20),
            S("finish",      null, TutorialEvent.Acknowledged,          1,   3, 10),
        };

        /// <summary>Shared steps plus the steps of the given stations, in catalogue order. A group of 4 gives each player one station.</summary>
        public static IReadOnlyList<TutorialStep> ForStations(IEnumerable<StationId> stations)
        {
            var set = new HashSet<StationId>(stations ?? throw new ArgumentNullException(nameof(stations)));
            var list = new List<TutorialStep>();
            foreach (var s in All)
                if (!s.Station.HasValue || set.Contains(s.Station.Value)) list.Add(s);
            return list;
        }

        /// <summary>The plan for one player. Null stations means every station (the 1 player run). A manual-only step is kept only when manualGearbox is true.</summary>
        public static IReadOnlyList<TutorialStep> Plan(IEnumerable<StationId> stations, bool manualGearbox)
        {
            var set = stations == null ? null : new HashSet<StationId>(stations);
            var list = new List<TutorialStep>();
            foreach (var s in All)
            {
                if (s.RequiresManual && !manualGearbox) continue;
                if (set != null && s.Station.HasValue && !set.Contains(s.Station.Value)) continue;
                list.Add(s);
            }
            return list;
        }

        public static double TotalDwellSeconds(IReadOnlyList<TutorialStep> steps) { double t = 0; foreach (var s in steps) t += s.DwellSeconds; return t; }
        public static double TotalExpectedSeconds(IReadOnlyList<TutorialStep> steps) { double t = 0; foreach (var s in steps) t += s.ExpectedSeconds; return t; }

        /// <summary>All localisation keys the tutorial uses.</summary>
        public static IReadOnlyList<string> AllKeys()
        {
            var keys = new List<string> { TutorialKeys.Skip, TutorialKeys.SkipHint, TutorialKeys.Replay, TutorialKeys.Progress, TutorialKeys.Done, TutorialKeys.SkippedNote };
            foreach (var s in All) keys.Add(s.PromptKey);
            return keys;
        }
    }
}
