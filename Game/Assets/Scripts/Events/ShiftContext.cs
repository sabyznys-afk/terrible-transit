namespace TerribleTransit.Events
{
    public enum DayPart { Morning, Day, Evening, Night }
    public enum Weather { Clear, Rain, Fog, Snow, Wind }

    /// <summary>Where and when a shift is driven. The host fills it in; it only changes how likely things are.</summary>
    public struct ShiftContext
    {
        public DayPart Time;
        public Weather Weather;
        /// <summary>0..1: raises the chance that a risky choice goes wrong.</summary>
        public float Difficulty;
        public bool Hills;
        /// <summary>A match, a concert or a festival is on along the route.</summary>
        public bool SpecialEvent;

        public bool Rush => Time == DayPart.Morning || Time == DayPart.Evening;
        public bool BadRoad => Weather == Weather.Rain || Weather == Weather.Fog || Weather == Weather.Snow;
    }

    /// <summary>How much more or less likely one of the 36 station events is in a context, percent (100 = as ever). ASSUMED, not tuned by play.</summary>
    public static class StationEventContext
    {
        public static int Percent(string eventId, in ShiftContext c)
        {
            bool night = c.Time == DayPart.Night;
            switch (eventId)
            {
                case "fog_bank": return c.Weather == Weather.Fog ? 400 : 30;
                case "ice_patch": return c.Weather == Weather.Snow ? 400 : c.Weather == Weather.Rain ? 100 : 25;
                case "gale_warning": return c.Weather == Weather.Wind ? 400 : c.Weather == Weather.Rain ? 150 : 50;
                case "runaway_umbrella": return c.Weather == Weather.Rain ? 300 : 30;
                case "duck_crossing": return night ? 25 : c.Weather == Weather.Rain ? 200 : 100;
                case "school_zone": return night ? 0 : c.Time == DayPart.Morning ? 300 : 100;
                case "school_outing": return night ? 0 : c.Time == DayPart.Evening ? 50 : 150;
                case "marching_band": case "street_parade": return night ? 0 : c.SpecialEvent ? 300 : 100;
                case "football_fans": return c.SpecialEvent ? 400 : c.Time == DayPart.Evening ? 200 : 50;
                case "wasp_aboard": return night || c.BadRoad ? 0 : 100;
                case "stuffy_cabin": return c.Weather == Weather.Clear && c.Time == DayPart.Day ? 200 : c.Weather == Weather.Snow ? 25 : 100;
                case "radiator_boil": case "engine_smoke": return c.Hills ? 200 : c.Weather == Weather.Snow ? 50 : 100;
                case "karaoke_hijack": case "singalong_demand": return night || c.Time == DayPart.Evening ? 200 : c.Time == DayPart.Morning ? 30 : 100;
                case "tight_connection": return c.Rush ? 200 : 100;
                default: return 100;
            }
        }
    }
}
