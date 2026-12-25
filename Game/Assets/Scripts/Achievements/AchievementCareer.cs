using System;
using System.Collections.Generic;
using System.Globalization;

namespace TerribleTransit.Achievements
{
    /// <summary>
    /// The running totals behind the facts no other save field holds. The game records what really happened; <see cref="Report"/> turns the
    /// totals into facts. They count from the first time they were tracked, not from the start of the company. Save format: one line,
    /// <c>1|streak|fares|events|recoveries|assists|stations|eventTypes|passengerTypes|firstTryLevels</c>, lists comma separated.
    /// A damaged line is refused as a whole.
    /// </summary>
    public sealed class AchievementCareer
    {
        /// <summary>Stars a shift needs to keep the streak going (the description of streak_5 and streak_15).</summary>
        public const int StreakStars = 4;
        const int MaxCount = 1000000, MaxVips = 1000; const long MaxFares = 10000000000L;

        public int StarStreak { get; private set; }
        public long LifetimeFares { get; private set; }
        public int EventsTotal { get; private set; }
        public int Recoveries { get; private set; }
        public int CrewAssists { get; private set; }
        public int Vips { get; private set; }
        readonly SortedSet<string> _stations = new SortedSet<string>(StringComparer.Ordinal), _events = new SortedSet<string>(StringComparer.Ordinal),
            _passengers = new SortedSet<string>(StringComparer.Ordinal), _firstTry = new SortedSet<string>(StringComparer.Ordinal);

        public int StationTypes => _stations.Count;
        public int EventTypes => _events.Count;
        public int PassengerTypes => _passengers.Count;
        public int FirstTryPasses => _firstTry.Count;

        /// <summary>One judged shift or level: a failed one has 0 stars.</summary>
        public void Shift(int stars, int fare)
        {
            StarStreak = stars >= StreakStars ? Math.Min(MaxCount, StarStreak + 1) : 0;
            if (fare > 0) LifetimeFares = Math.Min(MaxFares, LifetimeFares + fare);
        }

        public void EventLivedThrough() => EventsTotal = Math.Min(MaxCount, EventsTotal + 1);
        public void Recovered() => Recoveries = Math.Min(MaxCount, Recoveries + 1);
        public void Assisted() => CrewAssists = Math.Min(MaxCount, CrewAssists + 1);
        public void Vip(int delivered) { if (delivered > 0) Vips = (int)Math.Min(MaxVips, (long)Vips + delivered); }
        public void StationUsed(string station) => Add(_stations, station);
        public void EventSeen(string id) => Add(_events, id);
        public void PassengerDelivered(string archetype) => Add(_passengers, archetype);
        public void PassedFirstTry(int level) => Add(_firstTry, level.ToString(CultureInfo.InvariantCulture));

        static void Add(SortedSet<string> set, string id) { if (Valid(id)) set.Add(id); }

        static bool Valid(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            foreach (char c in id) if (!(char.IsLetterOrDigit(c) || c == '_')) return false;
            return true;
        }

        /// <summary>Adds the career facts to a batch.</summary>
        public FactBatch Report(FactBatch b) => b
            .Set(FactId.StarStreak, StarStreak).Set(FactId.LifetimeFares, LifetimeFares).Set(FactId.EventsTotal, EventsTotal)
            .Set(FactId.RecoveriesTotal, Recoveries).Set(FactId.CrewAssists, CrewAssists).Set(FactId.StationTypesUsed, StationTypes)
            .Set(FactId.EventTypesSeen, EventTypes).Set(FactId.PassengerTypesDelivered, PassengerTypes).Set(FactId.LevelFirstTryPasses, FirstTryPasses)
            .Set(FactId.VipDelivered, Vips);

        public string Write() => string.Join("|", "2", N(StarStreak), N(LifetimeFares), N(EventsTotal), N(Recoveries), N(CrewAssists),
            string.Join(",", _stations), string.Join(",", _events), string.Join(",", _passengers), string.Join(",", _firstTry), N(Vips));

        static string N(long n) => n.ToString(CultureInfo.InvariantCulture);

        /// <summary>False leaves an empty career: nothing of a damaged line is taken over.</summary>
        public static bool TryParse(string text, out AchievementCareer career)
        {
            career = new AchievementCareer();
            var p = text == null ? Array.Empty<string>() : text.Split('|');
            // version 1 has no VIP count at the end
            if (p.Length == 0 || !(p[0] == "1" && p.Length == 10 || p[0] == "2" && p.Length == 11)) return false;
            var c = new AchievementCareer();
            if (!Count(p[1], out int streak) || !long.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out long fares) || fares > MaxFares
                || !Count(p[3], out int events) || !Count(p[4], out int recoveries) || !Count(p[5], out int assists)) return false;
            c.StarStreak = streak; c.LifetimeFares = fares; c.EventsTotal = events; c.Recoveries = recoveries; c.CrewAssists = assists;
            var sets = new[] { c._stations, c._events, c._passengers, c._firstTry };
            for (int i = 0; i < sets.Length; i++)
                if (p[6 + i].Length > 0)
                    foreach (var id in p[6 + i].Split(','))
                        if (!Valid(id) || !sets[i].Add(id)) return false;
            if (p[0] == "2")
            {
                if (!Count(p[10], out int vips) || vips > MaxVips) return false;
                c.Vips = vips;
            }
            career = c;
            return true;
        }

        static bool Count(string s, out int n) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n <= MaxCount;
    }
}
