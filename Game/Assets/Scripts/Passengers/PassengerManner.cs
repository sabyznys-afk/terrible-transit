using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    public enum Temperament : byte { Calm, Restless, Watchful, Dreamy }
    public enum SitStyle : byte { Upright, Slouched, LeaningForward, TowardWindow, ArmsIn }
    /// <summary>A short movement of the arms or head on top of whatever else is going on.</summary>
    public enum Flourish : byte { None, Hail, RubHead, BrushDown, ShakeHead, Nod, Wave }

    /// <summary>
    /// How one person moves, apart from the next one of the same type: temper, tempo, stride, how they stand, sit and react. It follows
    /// from the passenger (or player) id and type alone, so every screen draws the same person. Engine-free. Presentation only; the
    /// numbers are design choices, not measurements, and await the owner's eye.
    /// </summary>
    public readonly struct PassengerManner
    {
        public readonly Temperament Temperament;
        /// <summary>Speed of gestures and reactions, around 1.</summary>
        public readonly float Tempo;
        /// <summary>Length of step, around 1: a longer step is taken less often.</summary>
        public readonly float Stride;
        /// <summary>Where in the walk cycle they set off, 0..1.</summary>
        public readonly float WalkPhase;
        /// <summary>Factor of the clip's arm swing; degrees of shoulder turn and of side sway at a full step.</summary>
        public readonly float ArmSwing, ShoulderTurn, HipSway;
        /// <summary>Standing: metres the hips go over one foot, and roughly how often they change over (s).</summary>
        public readonly float ShiftMetres, ShiftEvery;
        /// <summary>Seconds the body is behind the bus, and how far the arms go out against it (factor).</summary>
        public readonly float Reaction, Brace;
        /// <summary>How fast the head turns (degrees per second).</summary>
        public readonly float HeadSpeed;
        public readonly SitStyle Sits;
        /// <summary>Degrees: sideways lean in a seat; which way they stand in the bus, off straight ahead.</summary>
        public readonly float SitRoll, StandYaw;
        /// <summary>Where at a stop they stand, off their place in the queue (m right, m forward), and which way (degrees).</summary>
        public readonly float SpotRight, SpotAhead, SpotYaw;
        /// <summary>Seconds after the music starts before they join in.</summary>
        public readonly float CheerDelay;
        /// <summary>Puts an arm out to the coming bus; thanks the driver on the way out.</summary>
        public readonly bool Hails, Thanks;

        PassengerManner(Temperament temperament, float tempo, float stride, float walkPhase, float armSwing, float shoulderTurn, float hipSway,
            float shiftMetres, float shiftEvery, float reaction, float brace, float headSpeed, SitStyle sits, float sitRoll, float standYaw,
            float spotRight, float spotAhead, float spotYaw, float cheerDelay, bool hails, bool thanks)
        {
            Temperament = temperament; Tempo = tempo; Stride = stride; WalkPhase = walkPhase; ArmSwing = armSwing; ShoulderTurn = shoulderTurn; HipSway = hipSway;
            ShiftMetres = shiftMetres; ShiftEvery = shiftEvery; Reaction = reaction; Brace = brace; HeadSpeed = headSpeed; Sits = sits; SitRoll = sitRoll;
            StandYaw = standYaw; SpotRight = spotRight; SpotAhead = spotAhead; SpotYaw = spotYaw; CheerDelay = cheerDelay; Hails = hails; Thanks = thanks;
        }

        const ulong Draw = 0x4D414E4E4552UL;       // its own sequence, apart from the shift's, the look's and the pastimes'

        public static PassengerManner For(int id, string archetype)
        {
            ulong seed = Draw;
            if (archetype != null) foreach (var c in archetype) seed = seed * 31UL + c;
            var rng = new DeterministicRng(seed ^ ((ulong)(uint)id * 0x9E3779B97F4A7C15UL));
            float Range(float from, float to) => from + (to - from) * rng.NextFloat();

            var traits = PassengerTraits.For(archetype);
            float calm = 0.6f, restless = traits.Restless, watchful = traits.LookAround * 0.7f, dreamy = (traits.Window + traits.Reading) * 0.4f;
            float at = rng.NextFloat() * (calm + restless + watchful + dreamy);
            var temper = (at -= calm) < 0f ? Temperament.Calm : (at -= restless) < 0f ? Temperament.Restless
                : at - watchful < 0f ? Temperament.Watchful : Temperament.Dreamy;
            bool quick = temper == Temperament.Restless || temper == Temperament.Watchful;

            float tempo = Range(0.9f, 1.02f) + (temper == Temperament.Restless ? 0.1f : temper == Temperament.Dreamy ? -0.02f : 0.04f);
            // neighbours in the id sequence are far apart in the cycle whatever else is drawn: the golden ratio's fraction
            float phase = (float)((uint)id * 0.6180339887498949 % 1.0);
            var sits = temper == Temperament.Dreamy && rng.NextFloat() < 0.6f ? SitStyle.TowardWindow : (SitStyle)rng.NextInt(5);
            float standYaw = rng.NextFloat() < 0.6f ? Range(-12f, 12f) : Range(18f, 40f) * (rng.NextFloat() < 0.5f ? -1f : 1f);

            return new PassengerManner(temper, tempo, Range(0.96f, 1.04f), phase, Range(0.55f, 1.4f), Range(2f, 8f), Range(1f, 4f),
                Range(0.025f, 0.055f), Range(3f, 7f) * (temper == Temperament.Restless ? 0.6f : 1f),
                Range(0.07f, 0.28f) * (quick ? 0.7f : 1f), Range(0.6f, 1.35f), Range(120f, 200f) * (quick ? 1.25f : 1f),
                sits, Range(-4f, 4f), standYaw,
                Range(-0.15f, 0.15f), Range(-0.16f, 0.16f), Range(-32f, 32f), Range(0.1f, 2.8f),
                rng.NextFloat() < (quick ? 0.55f : 0.25f), rng.NextFloat() < 0.4f);
        }
    }

    public enum Gaze : byte { Ahead, Aside, Window, Neighbour, Front, Door, Down, Goal, Bus }

    /// <summary>What a person has around them to look at, this frame.</summary>
    public struct GazeContext
    {
        public bool Seated, Walking, AtStop, Neighbour, BusInSight, Startled, SpokenTo, Boarding, Leaving, Shaken, AtWheel;
    }

    /// <summary>
    /// Where one person looks and for how long, seeded by the id. What happens comes first (a jolt, the coming bus, somebody talking to
    /// them); otherwise the eyes wander as their temper has it. <see cref="Yaw"/> and <see cref="Pitch"/> are for <see cref="Gaze.Aside"/>
    /// (degrees, positive right and down). Engine-free. Presentation only.
    /// </summary>
    public sealed class GazeSchedule
    {
        const ulong Draw = 0x47415A45UL;
        readonly DeterministicRng _rng; readonly Temperament _temper; readonly float _reaction;
        float _left, _startled;
        Gaze _idle = Gaze.Ahead;

        public GazeSchedule(int id, in PassengerManner manner)
        {
            _rng = new DeterministicRng(Draw ^ ((ulong)(uint)id * 0x9E3779B97F4A7C15UL));
            _temper = manner.Temperament; _reaction = manner.Reaction;
            _left = Range(0.2f, 3f);
        }

        public Gaze Current { get; private set; }
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        public Gaze Tick(float dt, in GazeContext c)
        {
            _left -= dt;
            if (_left <= 0f) Wander(c);
            _startled = c.Startled ? _startled + dt : 0f;
            // a jolt: the head comes up and forward, each in their own time
            if (c.Startled && _startled >= _reaction) return Current = Gaze.Front;
            if (c.AtStop && c.BusInSight) return Current = _idle == Gaze.Aside && _temper == Temperament.Dreamy ? Gaze.Aside : Gaze.Bus;
            if (c.SpokenTo && c.Neighbour) return Current = Gaze.Neighbour;
            if (c.Walking)
            {
                if (c.Boarding && _idle != Gaze.Aside) return Current = Gaze.Front;      // a look at the driver on the way in
                if (c.Leaving) return Current = _idle == Gaze.Front ? Gaze.Front : Gaze.Door;
                return Current = _idle == Gaze.Aside ? Gaze.Aside : Gaze.Goal;           // where they mean to sit or stand
            }
            // what was wandering to something that is not there any more
            if (_idle == Gaze.Neighbour && !c.Neighbour) return Current = Gaze.Ahead;
            if (_idle == Gaze.Window && (c.AtStop || c.AtWheel)) return Current = Gaze.Aside;
            return Current = _idle;
        }

        void Wander(in GazeContext c)
        {
            float ahead = 3f, aside = 1.5f, window = c.AtStop || c.AtWheel ? 0f : 1f, neighbour = c.Neighbour ? 0.8f : 0f, front = c.AtStop ? 0f : 0.7f, down = c.AtWheel ? 0f : 0.6f;
            switch (_temper)
            {
                case Temperament.Restless: aside *= 2f; ahead *= 0.6f; down *= 1.5f; break;
                case Temperament.Watchful: neighbour *= 2.5f; aside *= 1.6f; front *= 1.5f; down *= 0.4f; break;
                case Temperament.Dreamy: window *= 3f; down *= 1.3f; aside *= 0.6f; break;
            }
            if (c.Shaken) { aside = 8f; neighbour *= 3f; down = 0f; }
            if (c.AtWheel) { ahead = 5f; aside = 3f; front = 0f; neighbour = 0f; }

            float at = _rng.NextFloat() * (ahead + aside + window + neighbour + front + down);
            _idle = (at -= ahead) < 0f ? Gaze.Ahead : (at -= aside) < 0f ? Gaze.Aside : (at -= window) < 0f ? Gaze.Window
                : (at -= neighbour) < 0f ? Gaze.Neighbour : (at -= front) < 0f ? Gaze.Front : Gaze.Down;

            bool quick = _temper == Temperament.Restless || c.Shaken;
            _left = Range(0.9f, 3.5f) * (quick ? 0.55f : _temper == Temperament.Dreamy ? 1.6f : 1f);
            float side = _rng.NextFloat() < 0.5f ? -1f : 1f;
            Yaw = c.AtWheel ? (side < 0f ? -48f : 38f) : side * Range(18f, 62f);        // a driver's look aside is at a mirror
            Pitch = c.AtWheel ? Range(-3f, 6f) : Range(-10f, 12f);
        }

        float Range(float from, float to) => from + (to - from) * _rng.NextFloat();
    }

    /// <summary>Which leg a standing person has their weight on: -1 left .. 1 right, moving over smoothly and then staying. Engine-free.</summary>
    public sealed class WeightShift
    {
        const ulong Draw = 0x53484946UL;
        public const float MoveSeconds = 0.9f;
        readonly DeterministicRng _rng; readonly float _every;
        float _from, _to, _t = 1f, _stay;

        public WeightShift(int id, float every)
        {
            _rng = new DeterministicRng(Draw ^ ((ulong)(uint)id * 0x9E3779B97F4A7C15UL));
            _every = Math.Max(1f, every);
            _from = _to = _rng.NextFloat() * 2f - 1f;
            _stay = _rng.NextFloat() * _every;
        }

        public float Value { get; private set; }

        public float Tick(float dt)
        {
            if (!(dt > 0f)) return Value;
            if (_t >= 1f)
            {
                _stay -= dt;
                if (_stay <= 0f)
                {
                    _from = _to;
                    float size = 0.35f + 0.65f * _rng.NextFloat();
                    // usually over to the other foot
                    _to = (_from > 0f) == (_rng.NextFloat() < 0.8f) ? -size : size;
                    _t = 0f; _stay = _every * (0.6f + 0.9f * _rng.NextFloat());
                }
            }
            else _t = Math.Min(1f, _t + dt / MoveSeconds);
            float u = _t * _t * (3f - 2f * _t);
            return Value = _from + (_to - _from) * u;
        }
    }
}
