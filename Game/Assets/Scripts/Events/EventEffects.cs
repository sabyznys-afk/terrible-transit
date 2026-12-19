using System.Collections.Generic;

namespace TerribleTransit.Events
{
    /// <summary>
    /// E04: which existing code-made effect (G08 catalogue id) plays for an event's ActiveVfxId and EndVfxId. The tell has its own effect;
    /// these two phases reuse the comic and damage ones. The same table is in Assets/Art/Vfx/events.vfxids.txt for the content validators
    /// (EventEffectsTests keeps the two equal). Candidate choices, nobody has seen them play.
    /// </summary>
    public static class EventEffects
    {
        // effect ids are built from their family: written whole they would read as string keys ("vfx.word.*") to the English-table check
        const string Comic = "vfx.comic.", Dmg = "vfx.dmg.";
        public const string FailedEffect = Dmg + "mood_down", FailedJoltEffect = Dmg + "hit_big";

        // event id -> { while it is active, when the crew sorted it out }
        static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            { "fog_bank", new[] { Comic + "exclaim", Comic + "poof" } },
            { "ice_patch", new[] { Comic + "sparkle", Comic + "poof" } },
            { "duck_crossing", new[] { Comic + "exclaim", Comic + "poof" } },
            { "roadworks", new[] { Comic + "exclaim", Comic + "poof" } },
            { "school_zone", new[] { Comic + "notes", Comic + "poof" } },
            { "cobblestones", new[] { Comic + "stars_dizzy", Comic + "poof" } },
            { "marching_band", new[] { Comic + "notes", Dmg + "mood_up" } },
            { "speed_camera", new[] { Comic + "exclaim", Comic + "poof" } },
            { "tight_connection", new[] { Comic + "speedlines", Comic + "poof" } },
            { "fuse_pop", new[] { Comic + "sparkle", Dmg + "fixed" } },
            { "nail_strip", new[] { Comic + "exclaim", Dmg + "fixed" } },
            { "radiator_boil", new[] { Comic + "sweat", Dmg + "fixed" } },
            { "dashboard_sparks", new[] { Comic + "sparkle", Dmg + "fixed" } },
            { "slow_puncture", new[] { Comic + "exclaim", Dmg + "fixed" } },
            { "engine_smoke", new[] { Comic + "sweat", Dmg + "fixed" } },
            { "loose_suitcases", new[] { Comic + "exclaim", Dmg + "fixed" } },
            { "parcel_rush", new[] { Comic + "exclaim", Dmg + "mood_up" } },
            { "gale_warning", new[] { Comic + "speedlines", Comic + "poof" } },
            { "fare_dodgers", new[] { Comic + "anger", Dmg + "mood_up" } },
            { "coin_shortage", new[] { Comic + "sweat", Dmg + "mood_up" } },
            { "school_outing", new[] { Comic + "notes", Dmg + "mood_up" } },
            { "football_fans", new[] { Comic + "notes", Dmg + "mood_up" } },
            { "karaoke_hijack", new[] { Comic + "notes", Dmg + "mood_up" } },
            { "crying_baby", new[] { Comic + "sweat", Dmg + "mood_up" } },
            { "singalong_demand", new[] { Comic + "hearts", Dmg + "mood_up" } },
            { "lost_tourists", new[] { Comic + "stars_dizzy", Dmg + "mood_up" } },
            { "rumour_panic", new[] { Comic + "sweat", Dmg + "mood_up" } },
            { "upside_down_map", new[] { Comic + "stars_dizzy", Dmg + "mood_up" } },
            { "closed_street", new[] { Comic + "anger", Comic + "poof" } },
            { "inspector_visit", new[] { Comic + "sweat", Dmg + "mood_up" } },
            { "seat_feud", new[] { Comic + "anger", Dmg + "mood_up" } },
            { "sticky_door", new[] { Comic + "anger", Dmg + "fixed" } },
            { "stuffy_cabin", new[] { Comic + "sweat", Dmg + "mood_up" } },
            { "wasp_aboard", new[] { Comic + "stars_dizzy", Dmg + "mood_up" } },
            { "runaway_umbrella", new[] { Comic + "exclaim", Dmg + "mood_up" } },
            { "street_parade", new[] { Comic + "notes", Dmg + "mood_up" } },
        };

        /// <summary>Effect shown while the event is active; null for an unknown event.</summary>
        public static string Active(string eventId) => Table.TryGetValue(eventId, out var r) ? r[0] : null;

        /// <summary>One-shot effect when the event is over; null for an unknown event and for an aborted one (nothing happened to the crew).</summary>
        public static string End(EventSpec spec, EventResult result)
        {
            if (spec == null || !Table.TryGetValue(spec.Id, out var r)) return null;
            if (result == EventResult.Resolved) return r[1];
            if (result == EventResult.Failed) return spec.FailJoltMps2 > 0f ? FailedJoltEffect : FailedEffect;
            return null;
        }
    }
}
