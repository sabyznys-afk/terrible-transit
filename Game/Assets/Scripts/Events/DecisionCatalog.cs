using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Events
{
    public enum DecisionCategory { Road, Passenger, Vehicle, Operational }
    /// <summary>What carrying a choice out takes on the road: nothing, standing still, or creeping along.</summary>
    public enum DecisionWork { None, Hold, Crawl }
    /// <summary>What a consequence does to the bus itself.</summary>
    public enum DecisionEffect { None, Jolt, Crowd, BlowFuse, FlatTyre, Overheat, Service }

    /// <summary>What follows: schedule seconds lost (negative = won back), cash, reputation and safety points, passenger mood.</summary>
    public struct Consequence
    {
        public float Delay; public int Money, Reputation, Safety; public float Mood;
        public DecisionEffect Effect; public int Amount;
    }

    public sealed class DecisionOption
    {
        public string Id;
        public DecisionWork Work;
        /// <summary>Seconds of standing or creeping.</summary>
        public float Seconds;
        /// <summary>Crawl: top speed, m/s. Well over it and the choice is botched.</summary>
        public float Mps;
        public Consequence Sure;
        /// <summary>Chance that it goes wrong (clear weather, difficulty 0); Bad then comes on top of Sure.</summary>
        public float Risk;
        public Consequence Bad;
    }

    /// <summary>One thing the crew has to decide about. All numbers are PROVISIONAL (assumed, not tuned by play).</summary>
    public sealed class DecisionSpec
    {
        public int Number;
        public string Id;
        public DecisionCategory Category;
        /// <summary>Whose call it is. With that seat empty anybody may answer.</summary>
        public StationId Decider;
        public DecisionOption[] Options;
        /// <summary>Nobody answers, or the chosen action is never finished.</summary>
        public Consequence Ignored;
        public float MinChaos;

        public string TitleKey => "decision." + Id + ".title";
        public string OptionKey(int i) => "decision." + Id + "." + Options[i].Id;
        public const string DoneKey = "decision.result.done", BotchedKey = "decision.result.botched", IgnoredKey = "decision.result.ignored";
    }

    /// <summary>The decisions. The 36 station events ask for a task to be done; these ask what to do at all.</summary>
    public static class DecisionCatalog
    {
        public const int Count = 20;
        public const float ChooseSeconds = 15f;
        /// <summary>A chosen action has twice its own time plus this to be finished.</summary>
        public const float WorkSlack = 12f;

        public static List<DecisionSpec> All()
        {
            const StationId D = StationId.Driver, N = StationId.Navigator, C = StationId.Conductor, O = StationId.DoorOperator,
                M = StationId.Mechanic, S = StationId.Supervisor;
            const DecisionCategory Road = DecisionCategory.Road, Pax = DecisionCategory.Passenger, Veh = DecisionCategory.Vehicle, Ops = DecisionCategory.Operational;
            var l = new List<DecisionSpec>(Count);

            // ---- road
            Add(l, "lane_closure", Road, D, C_(delay: 30, rep: -1, safety: -1),
                Crawl("merge_early", 10, 5, C_(delay: 15, safety: 1), 0f, C_(rep: -1, safety: -2)),
                Now("push_ahead", default, 0.35f, C_(money: -30, rep: -2, safety: -3, effect: DecisionEffect.Jolt)));
            Add(l, "accident_ahead", Road, N, C_(delay: 60, rep: -1),
                Hold("wait", 20, C_(delay: 10, safety: 1)),
                Now("detour", C_(delay: 20, money: -5, mood: -0.02f)),
                Crawl("squeeze_past", 8, 3, default, 0.25f, C_(money: -40, rep: -2, safety: -3, effect: DecisionEffect.Jolt)));
            L(l).MinChaos = 0.3f;
            Add(l, "congestion", Road, N, C_(delay: 55, mood: -0.08f),
                Now("sit_it_out", C_(delay: 45, mood: -0.05f)),
                Now("side_streets", C_(delay: 15, money: -4), 0.3f, C_(delay: 50, mood: -0.05f)));
            Add(l, "emergency_vehicle", Road, D, C_(money: -40, rep: -3, safety: -3),
                Hold("pull_over", 6, C_(rep: 1, safety: 2)),
                Now("carry_on", default, 0.5f, C_(money: -40, rep: -3, safety: -3)));
            Add(l, "diversion", Road, N, C_(delay: 60, rep: -1),
                Now("follow_signs", C_(delay: 35)),
                Crawl("old_route", 10, 4, C_(rep: 1), 0.4f, C_(delay: 40, money: -15, rep: -2, safety: -1)));
            Add(l, "stop_closure", Road, N, C_(rep: -2, mood: -0.06f),
                Hold("stop_short", 8, C_(delay: 5, rep: 1)),
                Now("skip_stop", C_(rep: -2, mood: -0.05f)),
                Hold("kerbside_drop", 4, C_(rep: 1), 0.3f, C_(rep: -2, safety: -4)));

            // ---- passengers
            Add(l, "lost_property", Pax, C, C_(rep: -2),
                Hold("wait_for_owner", 15, C_(rep: 3)),
                Now("send_to_depot", C_(money: -5, rep: 1)),
                Now("leave_it", C_(rep: -2), 0.2f, C_(rep: -2)));
            Add(l, "complaint", Pax, S, C_(rep: -3, mood: -0.04f),
                Now("refund", C_(money: -10, rep: 1, mood: 0.02f)),
                Hold("apologise", 8, C_(rep: 1), 0.35f, C_(rep: -3)),
                Now("dismiss", C_(rep: -1), 0.4f, C_(rep: -3, mood: -0.05f)));
            Add(l, "crowded_boarding", Pax, O, C_(rep: -2, safety: -2, mood: -0.05f),
                Hold("let_all_on", 6, C_(money: 12, safety: -3, mood: -0.05f, effect: DecisionEffect.Crowd, amount: 4)),
                Now("hold_the_door", C_(rep: -2)),
                Now("call_relief_bus", C_(delay: 5, money: -20, rep: 2)));
            Add(l, "refuses_to_leave", Pax, S, C_(delay: 30, safety: -2, mood: -0.05f),
                Hold("talk_them_off", 20, C_(rep: 1), 0.3f, C_(delay: 20, mood: -0.03f)),
                Hold("call_security", 8, C_(money: -15, safety: 1)),
                Now("ride_along", C_(safety: -2, mood: -0.04f)));
            Add(l, "sudden_illness", Pax, C, C_(rep: -5, safety: -6, mood: -0.05f),
                Hold("stop_and_call", 25, C_(delay: 20, rep: 3, safety: 3)),
                Now("next_stop", C_(delay: 10, rep: 1), 0.35f, C_(rep: -5, safety: -6)),
                Now("carry_on", C_(rep: -4, safety: -4, mood: -0.05f)));
            Add(l, "fare_standoff", Pax, C, C_(rep: -1, mood: -0.05f),
                Now("let_it_go", C_(rep: -1, mood: 0.02f)),
                Hold("insist", 8, C_(money: 4), 0.4f, C_(safety: -1, mood: -0.08f)),
                Hold("call_inspector", 20, C_(delay: 10, money: 15, mood: -0.03f)));

            // ---- vehicle
            Add(l, "warning_light", Veh, M, C_(safety: -2, effect: DecisionEffect.Overheat),
                Hold("check_now", 20, C_(safety: 2)),
                Now("drive_on", default, 0.4f, C_(safety: -2, effect: DecisionEffect.Overheat)),
                Crawl("ease_off", 12, 8, default, 0.15f, C_(safety: -1, effect: DecisionEffect.Overheat)));
            Add(l, "door_fault", Veh, O, C_(delay: 20, rep: -1, safety: -3),
                Hold("reset", 15, C_(safety: 1)),
                Now("wedge_it", C_(rep: -1, safety: -3), 0.3f, C_(rep: -2, safety: -2)));
            Add(l, "tyre_pressure", Veh, M, C_(delay: 20, safety: -3, effect: DecisionEffect.FlatTyre),
                Hold("change_now", 25, C_(money: -20, safety: 2)),
                Crawl("nurse_it", 20, 8, default, 0.3f, C_(delay: 20, safety: -2, effect: DecisionEffect.FlatTyre)));
            Add(l, "replacement_bus", Veh, S, C_(safety: -2, effect: DecisionEffect.BlowFuse),
                Hold("swap_vehicle", 40, C_(money: -35, safety: 4, effect: DecisionEffect.Service)),
                Now("keep_this_one", C_(safety: -1), 0.3f, C_(delay: 15, effect: DecisionEffect.BlowFuse)));
            L(l).MinChaos = 0.3f;

            // ---- operations
            Add(l, "demand_surge", Ops, S, C_(rep: -2, mood: -0.03f),
                Now("extra_pickup", C_(delay: 20, money: 10, mood: -0.02f, effect: DecisionEffect.Crowd, amount: 4)),
                Now("keep_timetable", C_(rep: -2)));
            Add(l, "running_late", Ops, N, C_(delay: 25, rep: -1),
                Now("skip_break", C_(delay: -30, safety: -2)),
                Hold("take_break", 15, C_(safety: 1)),
                Now("tell_riders", C_(rep: -1, mood: 0.03f)));
            Add(l, "special_service", Ops, S, C_(rep: -1),
                Hold("accept", 10, C_(money: 30, rep: 2, safety: -2, effect: DecisionEffect.Crowd, amount: 5)),
                Now("decline", C_(rep: -1)));
            Add(l, "late_connection", Ops, D, C_(rep: -1),
                Hold("wait_for_it", 20, C_(delay: 10, money: 8, rep: 2, effect: DecisionEffect.Crowd, amount: 2)),
                Now("leave_on_time", C_(rep: -1, mood: 0.02f)));
            return l;
        }

        /// <summary>The pacing definitions: one decision at a time, its slot long enough for the slowest choice.</summary>
        public static List<EventDefinition> Definitions(IReadOnlyList<DecisionSpec> specs)
        {
            var l = new List<EventDefinition>(specs.Count);
            foreach (var s in specs)
            {
                float longest = 0f; foreach (var o in s.Options) if (o.Seconds > longest) longest = o.Seconds;
                float window = ChooseSeconds + 2f * longest + WorkSlack + 3f;
                l.Add(new EventDefinition
                {
                    Id = s.Id, Weight = 3, CooldownSeconds = 300f, MinChaos = s.MinChaos, DurationMin = window, DurationMax = window,
                    BudgetCost = 1f, CanOverlap = false, TellVfxId = "", RequiredStations = new[] { s.Decider.ToString() }
                });
            }
            return l;
        }

        /// <summary>How likely a decision is in a context, percent. 0 = not then. ASSUMED.</summary>
        public static int Percent(string id, in ShiftContext c)
        {
            bool night = c.Time == DayPart.Night;
            switch (id)
            {
                case "lane_closure": return night ? 200 : 100;
                case "accident_ahead": return c.BadRoad ? 250 : 80;
                case "congestion": return night ? 0 : c.Rush ? 300 : 70;
                case "emergency_vehicle": return night ? 150 : 100;
                case "stop_closure": return c.Weather == Weather.Snow ? 200 : 80;
                case "lost_property": return c.Time == DayPart.Evening ? 200 : 100;
                case "complaint": return c.Rush ? 180 : night ? 50 : 100;
                case "crowded_boarding": return night ? 0 : c.Rush || c.SpecialEvent ? 300 : 60;
                // at night these two belong to the serious night incidents (DR-0034)
                case "refuses_to_leave": return night ? 0 : c.Time == DayPart.Evening ? 180 : 80;
                case "sudden_illness": return night ? 0 : 70;
                case "fare_standoff": return night ? 200 : 100;
                case "warning_light": return c.Hills ? 200 : 100;
                case "door_fault": return c.Weather == Weather.Snow ? 200 : 100;
                case "tyre_pressure": return c.Weather == Weather.Snow || c.Hills ? 150 : 100;
                case "demand_surge": return night ? 0 : c.SpecialEvent ? 300 : c.Rush ? 180 : 80;
                case "running_late": return c.Rush || c.BadRoad ? 200 : 80;
                case "special_service": return c.SpecialEvent ? 350 : c.Time == DayPart.Evening ? 120 : night ? 0 : 50;
                case "late_connection": return night ? 200 : 100;
                default: return 100;
            }
        }

        static DecisionSpec L(List<DecisionSpec> l) => l[l.Count - 1];

        static void Add(List<DecisionSpec> l, string id, DecisionCategory category, StationId decider, Consequence ignored, params DecisionOption[] options) =>
            l.Add(new DecisionSpec { Number = l.Count + 1, Id = id, Category = category, Decider = decider, Ignored = ignored, Options = options });

        static Consequence C_(float delay = 0f, int money = 0, int rep = 0, int safety = 0, float mood = 0f, DecisionEffect effect = DecisionEffect.None, int amount = 0) =>
            new Consequence { Delay = delay, Money = money, Reputation = rep, Safety = safety, Mood = mood, Effect = effect, Amount = amount };

        static DecisionOption Now(string id, Consequence sure, float risk = 0f, Consequence bad = default) =>
            new DecisionOption { Id = id, Sure = sure, Risk = risk, Bad = bad };
        static DecisionOption Hold(string id, float seconds, Consequence sure, float risk = 0f, Consequence bad = default) =>
            new DecisionOption { Id = id, Work = DecisionWork.Hold, Seconds = seconds, Sure = sure, Risk = risk, Bad = bad };
        static DecisionOption Crawl(string id, float seconds, float mps, Consequence sure, float risk = 0f, Consequence bad = default) =>
            new DecisionOption { Id = id, Work = DecisionWork.Crawl, Seconds = seconds, Mps = mps, Sure = sure, Risk = risk, Bad = bad };
    }
}
