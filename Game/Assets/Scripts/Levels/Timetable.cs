using System;
using System.Collections.Generic;

namespace TerribleTransit.Levels
{
    /// <summary>
    /// The morning's timetable: seconds from the start of the run by which the bus should be at each stop, built from the same
    /// assumptions as a level's time limit (<see cref="LevelRules.CleanLegSec"/>), so a crew on time at every stop beats the clock.
    /// Pure: the host and a client get the same times from the same level and route. It does not judge the level.
    /// </summary>
    public static class Timetable
    {
        public const int MorningStartSec = 6 * 3600;
        /// <summary>This much after the due time still counts as on time.</summary>
        public const float GraceSec = 20f;

        /// <param name="stopDistancesM">Stops in driving order, metres along the leg.</param>
        /// <param name="boardersPerStop">People expected to board at a stop.</param>
        /// <param name="slack">1 = a clean run; a level gives more.</param>
        /// <param name="startSec">When this leg begins.</param>
        public static float[] Build(IReadOnlyList<float> stopDistancesM, float boardersPerStop, float slack, float startSec = 0f)
        {
            if (stopDistancesM == null) throw new ArgumentNullException(nameof(stopDistancesM));
            float cruise = LevelRules.CruiseMps, braking = cruise / (2f * LevelRules.BrakeMps2);
            // what a stop costs after arriving: doors, boarding and pulling away again
            float served = cruise / (2f * LevelRules.AccelMps2) + 2f * LevelRules.DoorMoveSec + Math.Max(0f, boardersPerStop) * LevelRules.BoardSecPerPassenger;
            var due = new float[stopDistancesM.Count];
            for (int k = 0; k < due.Length; k++) due[k] = startSec + slack * (stopDistancesM[k] / cruise + k * (served + braking) + braking);
            return due;
        }

        /// <summary>One leg of a level, with the level's own slack. <paramref name="startSec"/> is when the leg before it was due to end.</summary>
        public static float[] ForLeg(LevelRules rules, int leg, IReadOnlyList<float> stopDistancesM, float startSec)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (leg < 0 || leg >= rules.Legs.Count) throw new ArgumentOutOfRangeException(nameof(leg));
            float boarders = (rules.MinWaiting + rules.MaxWaiting) * 0.5f * Math.Min(1f, rules.ClockBoardingScale);
            return Build(stopDistancesM, boarders, rules.TimeLimitSec / rules.CleanRunSec, startSec);
        }

        /// <summary>Seconds into the run at which a leg is due to begin: the clock is shared out as the legs' drives are long.</summary>
        public static float LegStartSec(LevelRules rules, int leg)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            float before = 0f, all = 0f;
            for (int i = 0; i < rules.Legs.Count; i++)
            {
                float clean = LevelRules.CleanLegSec(rules.Legs[i], 0f);
                all += clean; if (i < leg) before += clean;
            }
            return rules.TimeLimitSec * before / all;
        }

        /// <summary>The hour a level's shift begins, by its weather: a sunny level is the morning rush.</summary>
        public static int StartSecFor(LevelSky sky)
        {
            switch (sky)
            {
                case LevelSky.Fog: return MorningStartSec - 30 * 60;
                case LevelSky.Rain: return 7 * 3600;
                case LevelSky.Overcast: return 8 * 3600;
                case LevelSky.GoldenHour: return 17 * 3600;
                case LevelSky.Night: return 22 * 3600;
                default: return MorningStartSec;
            }
        }

        public static bool OnTime(float dueSec, float arrivedSec) => arrivedSec <= dueSec + GraceSec;

        /// <summary>Time of day as hours and minutes, the minute shown once it has begun.</summary>
        public static string Clock(int startSec, float elapsedSec)
        {
            int minutes = (int)((startSec + Math.Max(0f, elapsedSec)) / 60f) % (24 * 60);
            return (minutes / 60).ToString("00") + ":" + (minutes % 60).ToString("00");
        }
    }

    /// <summary>How many stops of a shift were reached in time. It only counts: nothing passes or fails on it.</summary>
    public sealed class Punctuality
    {
        bool[] _seen = new bool[0]; int _missed;
        public int Timed { get; private set; }
        public int InTime { get; private set; }

        /// <summary>Another road of the same shift; the counts carry on.</summary>
        /// <param name="alreadyDone">Stops behind the bus when the leg is picked up (a resumed shift): they are not counted.</param>
        public void StartLeg(int stops, Func<int, bool> alreadyDone = null, int missedAlready = 0)
        {
            _seen = new bool[Math.Max(0, stops)]; _missed = missedAlready;
            for (int i = 0; alreadyDone != null && i < _seen.Length; i++) _seen[i] = alreadyDone(i);
        }

        /// <param name="done">Whether a stop of this leg is served or passed.</param>
        /// <param name="missedThisLeg">Stops passed without serving on this leg so far.</param>
        public void Observe(Func<int, bool> done, int missedThisLeg, float elapsedSec, IReadOnlyList<float> due)
        {
            int fresh = 0, inTime = 0;
            for (int i = 0; i < _seen.Length && i < due.Count; i++)
            {
                if (_seen[i] || !done(i)) continue;
                _seen[i] = true; fresh++;
                if (Timetable.OnTime(due[i], elapsedSec)) inTime++;
            }
            int passed = Math.Max(0, missedThisLeg - _missed); _missed = missedThisLeg;
            Timed += fresh; InTime += Math.Max(0, Math.Min(inTime, fresh - passed));
        }
    }
}
