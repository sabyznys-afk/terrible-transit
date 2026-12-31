using TerribleTransit.Contracts;
using TerribleTransit.Events;
using TerribleTransit.Levels;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Game side of the shift's decisions and event context. Nothing calls it yet: see Documentation/Production/phase2/EVENTS.md for
    /// the three calls that switch it on.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>This shift's decisions, event context and account; null until NewHappenings.</summary>
        public ShiftHappenings Happenings { get; private set; }

        /// <summary>After the shift's Director, Runner and event world exist.</summary>
        void NewHappenings() => Happenings = new ShiftHappenings(Director, Runner, _eventWorld, ContextFor(Run?.Rules.Spec));

        /// <summary>Host and offline, after Runner.Tick. It begins and follows the station director by itself.</summary>
        void TickHappenings(float dt) => Happenings?.Tick(dt);

        /// <summary>The player's answer to the first open decision; null on foot. Host and offline only.</summary>
        public Result ChooseDecision(int option, StationId? by)
        {
            if (Happenings == null || Replica || Happenings.Runner.Running.Count == 0) return Result.Fail(ErrorCode.NotFound, "no decision");
            return Happenings.Choose(Happenings.Runner.Running[0].InstanceId, option, by);
        }

        /// <summary>A level's sky and hazard as the events see them; a free drive is a clear day.</summary>
        public static ShiftContext ContextFor(LevelSpec spec)
        {
            var c = new ShiftContext { Time = DayPart.Day, Weather = TerribleTransit.Events.Weather.Clear, Difficulty = 0.5f };
            if (spec == null) return c;
            c.Difficulty = spec.HazardIntensity;
            switch (spec.Sky)
            {
                case LevelSky.GoldenHour: c.Time = DayPart.Evening; break;
                case LevelSky.Overcast: c.Time = DayPart.Morning; break;
                case LevelSky.Rain: c.Weather = TerribleTransit.Events.Weather.Rain; break;
                case LevelSky.Fog: c.Time = DayPart.Morning; c.Weather = TerribleTransit.Events.Weather.Fog; break;
                case LevelSky.Night: c.Time = DayPart.Night; break;
            }
            return c;
        }
    }
}
