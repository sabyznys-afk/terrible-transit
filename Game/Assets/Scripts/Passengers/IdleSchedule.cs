using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers
{
    public enum IdleAction : byte { None, LookAround, LookOutWindow, Phone, Watch, Read, Talk, AdjustClothes, ShiftWeight }

    /// <summary>
    /// One rider's own things to do while nothing else is asked of them: which, when and for how long. Weighted by the type's
    /// <see cref="PassengerTraits"/> and seeded by the id, so no two riders move together and a rider behaves the same on every
    /// screen that saw them arrive. Presentation only: nothing here changes the simulation.
    /// </summary>
    public sealed class IdleSchedule
    {
        const ulong Draw = 0x49444C45UL;
        const int Kinds = 9;
        readonly DeterministicRng _rng; readonly PassengerTraits _traits;
        readonly float[] _weights = new float[Kinds];
        float _wait;

        public IdleSchedule(int id, string archetype)
        {
            _traits = PassengerTraits.For(archetype);
            _rng = new DeterministicRng(Draw ^ ((ulong)(uint)id * 0x9E3779B97F4A7C15UL));
            _wait = Range(0.5f, 6f);
        }

        public IdleAction Current { get; private set; }
        /// <summary>Seconds into the current action, and how long it lasts.</summary>
        public float Elapsed { get; private set; }
        public float Duration { get; private set; }

        public IdleAction Tick(float dt, bool seated, bool neighbour)
        {
            if (!(dt > 0f)) return Current;
            if (Current != IdleAction.None)
            {
                Elapsed += dt;
                if (Elapsed < Duration && Fits(Current, seated, neighbour)) return Current;
                Current = IdleAction.None; Elapsed = Duration = 0f;
                _wait = (9f - 6f * _traits.Restless) * Range(0.6f, 1.4f);
                return Current;
            }
            _wait -= dt;
            if (_wait > 0f) return Current;

            float total = 0f;
            for (int i = 1; i < Kinds; i++) total += _weights[i] = Fits((IdleAction)i, seated, neighbour) ? Weight((IdleAction)i) : 0f;
            float at = _rng.NextFloat() * total;
            for (int i = 1; i < Kinds && Current == IdleAction.None; i++)
            {
                at -= _weights[i];
                if (at < 0f && _weights[i] > 0f) Current = (IdleAction)i;
            }
            Duration = Current == IdleAction.None ? 0f : Length(Current); Elapsed = 0f;
            if (Current == IdleAction.None) _wait = 3f;
            return Current;
        }

        static bool Fits(IdleAction action, bool seated, bool neighbour) =>
            action == IdleAction.Talk ? neighbour : action != IdleAction.ShiftWeight || !seated;

        float Weight(IdleAction action)
        {
            switch (action)
            {
                case IdleAction.LookAround: return _traits.LookAround;
                case IdleAction.LookOutWindow: return _traits.Window;
                case IdleAction.Phone: return _traits.Phone;
                case IdleAction.Watch: return _traits.Watch;
                case IdleAction.Read: return _traits.Reading;
                case IdleAction.Talk: return _traits.Talk;
                case IdleAction.AdjustClothes: return _traits.Tidy;
                default: return _traits.Fidget;
            }
        }

        float Length(IdleAction action)
        {
            switch (action)
            {
                case IdleAction.LookAround: return Range(2f, 4f);
                case IdleAction.LookOutWindow: return Range(4f, 9f);
                case IdleAction.Phone: return Range(6f, 14f);
                case IdleAction.Watch: return Range(1.5f, 2.5f);
                case IdleAction.Read: return Range(8f, 18f);
                case IdleAction.Talk: return Range(4f, 10f);
                case IdleAction.AdjustClothes: return Range(1.5f, 2.5f);
                default: return Range(2f, 3f);
            }
        }

        float Range(float from, float to) => from + (to - from) * _rng.NextFloat();
    }
}
