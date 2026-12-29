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

        public static bool OnTime(float dueSec, float arrivedSec) => arrivedSec <= dueSec + GraceSec;

        /// <summary>Time of day as hours and minutes, the minute shown once it has begun.</summary>
        public static string Clock(int startSec, float elapsedSec)
        {
            int minutes = (int)((startSec + Math.Max(0f, elapsedSec)) / 60f) % (24 * 60);
            return (minutes / 60).ToString("00") + ":" + (minutes % 60).ToString("00");
        }
    }
}
