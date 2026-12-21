using System;

namespace TerribleTransit.Sim
{
    /// <summary>How hurt the bus looks: the three damage models of the bus art (damage_light, damage_heavy, damage_wrecked) or none.</summary>
    public enum BusWreckState { Clean = 0, Light = 1, Heavy = 2, Wrecked = 3 }

    /// <summary>
    /// Bus health as the bus art shows it. Pure C#, deterministic, no network state: the host and a single-player game read it from
    /// <see cref="BusDamage"/>; a client, which is sent no wear or failure mask, estimates it from the road hits it is told about.
    /// A state is entered at its threshold and left only <see cref="Hysteresis"/> above it, so a bus on the edge does not flicker.
    /// Numbers are first-pass tuning (assumed, not measured), changeable, not approved by the design owner.
    /// </summary>
    public sealed class BusWreck
    {
        /// <summary>Health at or below which a state is entered.</summary>
        public const float LightAt = 0.94f, HeavyAt = 0.75f, WreckedAt = 0.45f;
        public const float Hysteresis = 0.03f;
        /// <summary>Health lost per failed system on top of the mean wear (a failed system is damage you can see).</summary>
        public const float FailedPenalty = 0.07f;
        /// <summary>A client's estimate: health lost per road hit.</summary>
        public const float HitPenalty = 0.10f;

        /// <summary>1 = new, 0 = wrecked: the mean wear of the five systems and a penalty per failed system.</summary>
        public static float Health01(BusDamage damage)
        {
            if (damage == null) return 1f;
            float wear = 0f; int failed = 0;
            for (int i = 0; i < BusDamage.SystemCount; i++) { var s = (BusSystem)i; wear += damage.Wear(s); if (damage.IsFailed(s)) failed++; }
            return Clamp01(1f - wear / BusDamage.SystemCount / BusDamage.WearMax - FailedPenalty * failed);
        }

        /// <summary>The client's estimate from the road hits of the shift (the one damage figure its view carries).</summary>
        public static float HealthFromHits(int roadHits) => Clamp01(1f - HitPenalty * Math.Max(0, roadHits));

        /// <summary>The threshold at which a state is entered (Clean has none).</summary>
        public static float EnterAt(BusWreckState state) =>
            state == BusWreckState.Light ? LightAt : state == BusWreckState.Heavy ? HeavyAt : state == BusWreckState.Wrecked ? WreckedAt : 2f;

        /// <summary>The state of a health value with no memory (no hysteresis).</summary>
        public static BusWreckState Classify(float health01) =>
            health01 <= WreckedAt ? BusWreckState.Wrecked : health01 <= HeavyAt ? BusWreckState.Heavy : health01 <= LightAt ? BusWreckState.Light : BusWreckState.Clean;

        public BusWreckState State { get; private set; }

        /// <summary>A new shift: a new bus.</summary>
        public void Reset() => State = BusWreckState.Clean;

        /// <summary>Feeds the health now; returns the state to show. Worse is shown at once, better only past the hysteresis. NaN is ignored.</summary>
        public BusWreckState Update(float health01)
        {
            if (float.IsNaN(health01)) return State;
            health01 = Clamp01(health01);
            while (State < BusWreckState.Wrecked && health01 <= EnterAt(State + 1)) State++;
            while (State > BusWreckState.Clean && health01 >= EnterAt(State) + Hysteresis) State--;
            return State;
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
