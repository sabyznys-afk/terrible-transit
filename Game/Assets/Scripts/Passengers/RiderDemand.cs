using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    // EX-P: who is waiting where, when, and where they are bound. Pure and seed-deterministic.
    // EVERY weight and factor is PROVISIONAL and ASSUMED (no ridership data behind them).

    public enum TimeBand : byte { EarlyMorning, MorningRush, Midday, SchoolRun, EveningRush, Evening, Night }
    public enum DayKind : byte { Weekday, Saturday, Sunday }
    public enum SpecialEvent : byte { None, Match, Concert, Festival }
    public enum PlaceKind : byte { Residential, CityCentre, Business, School, University, Station, Shopping, Hospital, Stadium, Park, Waterfront, Industrial }

    public readonly struct DemandContext
    {
        public readonly TimeBand Band; public readonly DayKind Day; public readonly SpecialEvent Event;
        public DemandContext(TimeBand band, DayKind day = DayKind.Weekday, SpecialEvent special = SpecialEvent.None) { Band = band; Day = day; Event = special; }

        /// <summary>The band for a clock hour (0..24, wrapped). Weekends have no rush hours and no school run.</summary>
        public static DemandContext At(float hour, DayKind day = DayKind.Weekday, SpecialEvent special = SpecialEvent.None)
        {
            float h = float.IsNaN(hour) || float.IsInfinity(hour) ? 12f : ((hour % 24f) + 24f) % 24f;
            var band = h < 5f ? TimeBand.Night : h < 7f ? TimeBand.EarlyMorning : h < 9.5f ? TimeBand.MorningRush : h < 14.5f ? TimeBand.Midday
                : h < 16.5f ? TimeBand.SchoolRun : h < 19f ? TimeBand.EveningRush : h < 23f ? TimeBand.Evening : TimeBand.Night;
            if (day != DayKind.Weekday && (band == TimeBand.MorningRush || band == TimeBand.SchoolRun)) band = TimeBand.Midday;
            if (day != DayKind.Weekday && band == TimeBand.EveningRush) band = TimeBand.Evening;
            return new DemandContext(band, day, special);
        }
    }

    /// <summary>One generated rider: everything needed to make (or remake, after a checkpoint) the passenger.</summary>
    public readonly struct RiderSpec
    {
        public readonly int Id, BoardStop, Destination; public readonly RiderSegment Segment; public readonly string Look; public readonly JourneyReason Reason;
        public RiderSpec(int id, RiderSegment segment, string look, int boardStop, int destination, JourneyReason reason)
        { Id = id; Segment = segment; Look = look; BoardStop = boardStop; Destination = destination; Reason = reason; }

        /// <param name="card">The rule card for (archetype id, passenger id); null = the archetype's own card.</param>
        public PassengerAgent CreateAgent(Func<string, int, IRuleCard> card = null)
        {
            var c = card?.Invoke(Look, Id) ?? (IRuleCard)ArchetypeRuleCards.Create(Look, "rider" + Id) ?? new RuleCardData { CardId = "rider" + Id, ArchetypeId = Look };
            var a = new PassengerAgent(Id, Look, c, new RiderBehaviour(Segment, Look, Destination, Reason));
            a.Destination = Destination;
            return a;
        }
    }

    public static class RiderDemand
    {
        // columns as RiderSegment:   comm stud eld tour offc parent lugg wchr mobil hurry cycl
        static readonly float[][] ByBand =
        {
            new[] { 40f,  3f,  4f,  2f, 15f,  2f, 10f, 1f,   2f, 10f, 5f },   // EarlyMorning
            new[] { 24f, 16f,  4f,  3f, 24f,  8f,  3f, 1.5f, 2f, 12f, 5f },   // MorningRush
            new[] { 10f, 10f, 24f, 14f,  6f, 12f,  8f, 3f,   9f,  3f, 3f },   // Midday
            new[] { 10f, 30f, 10f,  8f,  5f, 18f,  4f, 2.5f, 5f,  5f, 3f },   // SchoolRun
            new[] { 26f, 12f,  4f,  5f, 26f,  6f,  5f, 1.5f, 2f, 12f, 5f },   // EveningRush
            new[] { 18f, 22f,  4f, 16f, 10f,  2f,  9f, 2f,   2f,  8f, 3f },   // Evening
            new[] { 20f, 28f,  1f, 12f,  6f,  0f, 12f, 1f,   1f, 10f, 2f },   // Night
        };
        static readonly float[] CountByBand = { 0.5f, 1.8f, 0.8f, 1.3f, 1.7f, 0.8f, 0.35f };
        const ulong Salt = 0x44454D414E44UL;

        /// <summary>Relative share of each segment among the people at a stop of this kind. No cyclists where the bus has nowhere for a bike.</summary>
        public static float[] Weights(in DemandContext ctx, PlaceKind from, bool bikesCarried = true)
        {
            var w = (float[])ByBand[(int)ctx.Band].Clone();
            void Mul(RiderSegment s, float f) => w[(int)s] *= f;

            if (ctx.Day != DayKind.Weekday)
            {
                Mul(RiderSegment.OfficeWorker, 0.15f); Mul(RiderSegment.Commuter, 0.4f); Mul(RiderSegment.Student, 0.7f); Mul(RiderSegment.InAHurry, 0.6f);
                Mul(RiderSegment.Tourist, 1.8f); Mul(RiderSegment.ParentWithChild, 1.5f); Mul(RiderSegment.Cyclist, 1.3f);
                if (ctx.Day == DayKind.Sunday) Mul(RiderSegment.Elderly, 1.3f);
            }
            switch (from)
            {
                case PlaceKind.School: Mul(RiderSegment.Student, 4f); Mul(RiderSegment.ParentWithChild, 2.5f); break;
                case PlaceKind.University: Mul(RiderSegment.Student, 4f); Mul(RiderSegment.Cyclist, 1.5f); break;
                case PlaceKind.Business: Mul(RiderSegment.OfficeWorker, 2.5f); Mul(RiderSegment.Commuter, 1.3f); break;
                case PlaceKind.Station: Mul(RiderSegment.LuggageCarrier, 4f); Mul(RiderSegment.Tourist, 1.5f); Mul(RiderSegment.InAHurry, 2f); break;
                case PlaceKind.Hospital: Mul(RiderSegment.Elderly, 2f); Mul(RiderSegment.MobilityAid, 3f); Mul(RiderSegment.WheelchairUser, 3f); break;
                case PlaceKind.CityCentre: Mul(RiderSegment.Tourist, 2f); break;
                case PlaceKind.Shopping: Mul(RiderSegment.Elderly, 1.5f); Mul(RiderSegment.ParentWithChild, 1.5f); break;
                case PlaceKind.Park: case PlaceKind.Waterfront: Mul(RiderSegment.Tourist, 1.8f); Mul(RiderSegment.Cyclist, 2f); Mul(RiderSegment.ParentWithChild, 1.5f); break;
                case PlaceKind.Industrial: Mul(RiderSegment.Commuter, 2f); Mul(RiderSegment.OfficeWorker, 0.4f); break;
            }
            switch (ctx.Event)
            {
                case SpecialEvent.Match: Mul(RiderSegment.Student, 1.8f); Mul(RiderSegment.Tourist, 1.8f); Mul(RiderSegment.InAHurry, 1.5f); break;
                case SpecialEvent.Concert: Mul(RiderSegment.Student, 2.5f); Mul(RiderSegment.Elderly, 0.6f); break;
                case SpecialEvent.Festival: Mul(RiderSegment.Tourist, 2.5f); Mul(RiderSegment.Student, 1.5f); break;
            }
            if (!bikesCarried) w[(int)RiderSegment.Cyclist] = 0f;
            return w;
        }

        /// <summary>Factor on the ordinary number of people waiting.</summary>
        public static float CrowdFactor(in DemandContext ctx, PlaceKind from)
        {
            float f = CountByBand[(int)ctx.Band];
            if (ctx.Band == TimeBand.MorningRush && (from == PlaceKind.Residential || from == PlaceKind.Station)) f *= 1.3f;
            if (ctx.Band == TimeBand.EveningRush && (from == PlaceKind.Business || from == PlaceKind.CityCentre || from == PlaceKind.Station)) f *= 1.4f;
            if (ctx.Band == TimeBand.SchoolRun && from == PlaceKind.School) f *= 2f;
            if (ctx.Day != DayKind.Weekday) f *= 0.8f;
            if (ctx.Day == DayKind.Saturday && ctx.Band == TimeBand.Midday && (from == PlaceKind.Shopping || from == PlaceKind.CityCentre)) f *= 1.8f;
            if (ctx.Event == SpecialEvent.Match || ctx.Event == SpecialEvent.Concert)
                f *= from == PlaceKind.Stadium ? 3f : from == PlaceKind.Station || from == PlaceKind.CityCentre ? 1.3f : 1f;
            if (ctx.Event == SpecialEvent.Festival && (from == PlaceKind.Park || from == PlaceKind.CityCentre || from == PlaceKind.Waterfront)) f *= 2f;
            return f;
        }

        public static JourneyReason ReasonFor(RiderSegment segment, in DemandContext ctx, PlaceKind from, DeterministicRng rng)
        {
            if (ctx.Event != SpecialEvent.None)
            {
                if (from == PlaceKind.Stadium) return JourneyReason.Home;
                if (rng.NextFloat() < (segment == RiderSegment.Elderly || segment == RiderSegment.MobilityAid ? 0.1f : 0.4f)) return JourneyReason.Event;
            }
            bool morning = ctx.Band == TimeBand.EarlyMorning || ctx.Band == TimeBand.MorningRush;
            bool late = ctx.Band == TimeBand.Evening || ctx.Band == TimeBand.Night;
            bool homeward = late || ctx.Band == TimeBand.EveningRush;
            bool work = ctx.Day == DayKind.Weekday;
            switch (segment)
            {
                case RiderSegment.Commuter:
                case RiderSegment.OfficeWorker: return homeward ? JourneyReason.Home : morning && work ? JourneyReason.Work : JourneyReason.Errand;
                case RiderSegment.Student:
                    if (morning && work) return rng.NextFloat() < 0.6f ? JourneyReason.School : JourneyReason.University;
                    if (ctx.Band == TimeBand.SchoolRun || ctx.Band == TimeBand.EveningRush) return JourneyReason.Home;
                    return late ? (rng.NextFloat() < 0.6f ? JourneyReason.NightOut : JourneyReason.Home) : JourneyReason.Leisure;
                case RiderSegment.ParentWithChild:
                    if (morning && work) return JourneyReason.School;
                    if (ctx.Band == TimeBand.SchoolRun || homeward) return JourneyReason.Home;
                    return rng.NextFloat() < 0.6f ? JourneyReason.Shopping : JourneyReason.Leisure;
                case RiderSegment.Tourist: return from != PlaceKind.Station && rng.NextFloat() < 0.8f ? JourneyReason.Sightseeing : JourneyReason.Travel;
                case RiderSegment.LuggageCarrier: return homeward && rng.NextFloat() < 0.5f ? JourneyReason.Home : JourneyReason.Travel;
                case RiderSegment.InAHurry: return homeward ? JourneyReason.Home : morning && work ? JourneyReason.Work : rng.NextFloat() < 0.5f ? JourneyReason.Travel : JourneyReason.Errand;
                case RiderSegment.Cyclist: return morning && work ? JourneyReason.Work : homeward ? JourneyReason.Home : JourneyReason.Leisure;
                default:        // elderly, wheelchair and mobility-aid users
                    if (late) return JourneyReason.Home;
                    if (morning && work && segment == RiderSegment.WheelchairUser && rng.NextFloat() < 0.5f) return JourneyReason.Work;
                    float r = rng.NextFloat();
                    return r < 0.35f ? JourneyReason.Medical : r < 0.7f ? JourneyReason.Shopping : JourneyReason.Leisure;
            }
        }

        static float Pull(JourneyReason reason, PlaceKind to)
        {
            switch (reason)
            {
                case JourneyReason.Work: return to == PlaceKind.Business ? 5f : to == PlaceKind.Industrial ? 3f : to == PlaceKind.CityCentre ? 2f : 0f;
                case JourneyReason.Home: return to == PlaceKind.Residential ? 6f : 0f;
                case JourneyReason.School: return to == PlaceKind.School ? 8f : 0f;
                case JourneyReason.University: return to == PlaceKind.University ? 8f : 0f;
                case JourneyReason.Shopping: return to == PlaceKind.Shopping ? 6f : to == PlaceKind.CityCentre ? 4f : 0f;
                case JourneyReason.Leisure: return to == PlaceKind.CityCentre || to == PlaceKind.Park || to == PlaceKind.Waterfront ? 3f : 0f;
                case JourneyReason.Sightseeing: return to == PlaceKind.Waterfront ? 4f : to == PlaceKind.CityCentre ? 3f : to == PlaceKind.Park ? 2f : 0f;
                case JourneyReason.Medical: return to == PlaceKind.Hospital ? 10f : 0f;
                case JourneyReason.Travel: return to == PlaceKind.Station ? 10f : 0f;
                case JourneyReason.NightOut: return to == PlaceKind.CityCentre ? 6f : to == PlaceKind.Waterfront ? 2f : 0f;
                case JourneyReason.Event: return to == PlaceKind.Stadium ? 10f : to == PlaceKind.Park ? 2f : 0f;
                default: return 0f;
            }
        }

        /// <summary>A later stop, drawn towards places that suit the reason; -1 when there is none ahead.</summary>
        public static int DestinationFor(JourneyReason reason, IReadOnlyList<PlaceKind> line, int boardStop, DeterministicRng rng)
        {
            if (line == null || boardStop < 0 || boardStop >= line.Count - 1) return -1;
            float total = 0f; for (int i = boardStop + 1; i < line.Count; i++) total += 0.3f + Pull(reason, line[i]);
            float r = rng.NextFloat() * total;
            for (int i = boardStop + 1; i < line.Count; i++) { r -= 0.3f + Pull(reason, line[i]); if (r < 0f) return i; }
            return line.Count - 1;
        }

        static int Draw(float[] weights, DeterministicRng rng)
        {
            float total = 0f; foreach (var x in weights) total += x;
            float r = rng.NextFloat() * total;
            for (int i = 0; i < weights.Length; i++) { r -= weights[i]; if (r < 0f) return i; }
            return (int)RiderSegment.Commuter;
        }

        /// <summary>
        /// The people at one stop of a line. Depends only on the arguments (each stop has its own sequence), so the same seed gives the
        /// same crowd after a restart. Nobody waits at the last stop. Ids run from firstId.
        /// </summary>
        public static List<RiderSpec> AtStop(ulong seed, in DemandContext ctx, IReadOnlyList<PlaceKind> line, int stop, float ordinaryCount, int firstId, bool bikesCarried = true)
        {
            var list = new List<RiderSpec>();
            if (line == null || stop < 0 || stop >= line.Count - 1 || !(ordinaryCount > 0f) || ordinaryCount > 1000f) return list;
            var rng = new DeterministicRng(seed ^ Salt ^ ((ulong)(stop + 1) * 0x9E3779B97F4A7C15UL));
            float expected = ordinaryCount * CrowdFactor(ctx, line[stop]);
            int n = (int)expected; if (rng.NextFloat() < expected - n) n++;
            var weights = Weights(ctx, line[stop], bikesCarried);
            for (int k = 0; k < n; k++)
            {
                var segment = (RiderSegment)Draw(weights, rng);
                var looks = RiderProfiles.For(segment).Looks;
                string look = looks[rng.NextInt(looks.Count)];
                var reason = ReasonFor(segment, ctx, line[stop], rng);
                list.Add(new RiderSpec(firstId + k, segment, look, stop, DestinationFor(reason, line, stop, rng), reason));
            }
            return list;
        }
    }
}
