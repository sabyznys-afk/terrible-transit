using System;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The night shift: free driving at night with fewer passengers. Stops fill again, the last stop ends nothing, and only
    /// the driver's own "End shift" closes it. All numbers are PROVISIONAL tuning values, not measured or playtested.
    /// </summary>
    public sealed class NightRules
    {
        /// <summary>Passengers at a stop as a share of a day shift's.</summary>
        public float Density = 0.4f;
        /// <summary>How long a served stop stays closed, in seconds of play.</summary>
        public float QuietMinSec = 90f, QuietMaxSec = 180f;

        /// <summary>
        /// What an ended night shift is judged on: the calls made. No stop is missed, whoever still sits aboard is not counted
        /// against the driver, and mistakes are per route's worth of calls so that a long shift is not marked down for being long.
        /// </summary>
        public static ShiftStats Stats(DemoShift shift)
        {
            float routes = Math.Max(1f, shift.Calls / (float)shift.StopCount);
            int mistakes = shift.DisputesLost + shift.Roof.Lost + shift.Supervisor.Overruled + shift.RestoredMistakes + shift.IncidentsIgnored;
            return new ShiftStats
            {
                Stops = shift.Calls, Missed = 0, Delivered = shift.Delivered, LeftAngry = shift.LeftAngry,
                Mistakes = (int)(mistakes / routes)
            };
        }

        /// <summary>Whether enough was done for stars, reputation and company progress.</summary>
        public static bool CountsAsShift(int calls, int stops) => stops > 0 && calls >= stops;

        /// <summary>A route's pay for every route's worth of stops where somebody got on or off.</summary>
        public static int Pay(int routePay, int calls, int stops) =>
            calls > 0 && stops > 0 ? (int)Math.Round(routePay * (calls / (double)stops)) : 0;
    }
}
