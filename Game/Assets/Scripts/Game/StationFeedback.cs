using TerribleTransit.Contracts;
using TerribleTransit.Stations;

namespace TerribleTransit.Game
{
    /// <summary>
    /// What to tell a player whose station button did nothing, or did something that needs a second step: one string key per reason.
    /// Pure C#. The reasons are the details the station logic reports; an unknown one gets the station's general line.
    /// </summary>
    public static class StationFeedback
    {
        /// <summary>The key of the line, or null when there is nothing to say (the action worked).</summary>
        public static string Key(StationId station, Result result)
        {
            if (result.IsOk) return null;
            switch (result.Detail)
            {
                case "bus moving": return "hud.fail.bus_moving";
                case "no money": return "crash.no_money";
                case "doorway": return "hud.fail.doorway";
                case "gear fast": return "hud.fail.gear_fast";
                case "gear slow": return "hud.fail.gear_slow";
                case "gear moving": return "hud.fail.gear_moving";
                case "gear busy": return "hud.fail.gear_busy";
                case "stuck": return "hud.fail.door_stuck";
                case "jammed": return "hud.fail.door_jammed";
                case "dispute": return "hud.fail.dispute";
                case "not at the rack": return "hud.fail.rack";
                case "no stamps": return "hud.fail.no_stamps";
                case "pa cooldown": return "hud.fail.pa_cooldown";
                case "pa on air": return "hud.fail.pa_on_air";
                case "nobody tired": return "hud.fail.rest_nobody";
                case "cooldown": return "hud.fail.rest_cooldown";
            }
            return "hud.fail." + ShiftHud.Keys[System.Array.IndexOf(ShiftHud.Order, station)];
        }
    }
}
