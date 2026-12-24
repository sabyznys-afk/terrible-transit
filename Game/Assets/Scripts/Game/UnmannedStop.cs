using System;
using System.Collections.Generic;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A bus with nobody at the wheel does not roll on for ever: Clunky Auto brings it to the next stop it can still halt at and
    /// leaves it standing there. It goes on only when told to (<see cref="DriveOn"/>, the recovery layer's scooter order) or when
    /// somebody takes the wheel and leaves it again (<see cref="Clear"/>). Pure C#; it only names the top speed. UNPLAYED numbers.
    /// </summary>
    public sealed class UnmannedStop
    {
        /// <summary>The bus slows with this, and takes a stop only if halting at it needs no more than the second figure.</summary>
        public const float BrakeMps2 = 2f, MaxBrakeMps2 = 3f;
        /// <summary>The last metres are crawled, so that the bus gets there.</summary>
        public const float CreepMps = 1f, ArriveM = 1f;
        public const float StoodMps = 0.5f;

        bool _chosen;
        float _past = float.MinValue;       // stops at or before this are done with: DriveOn never picks the same one again

        /// <summary>The stop the bus is making for, or -1 (none chosen yet, or none left ahead: it then stands where it can).</summary>
        public int Target { get; private set; } = -1;
        /// <summary>The bus has come to rest and is waiting for somebody.</summary>
        public bool Waiting { get; private set; }

        /// <summary>Somebody is at the wheel: forget everything.</summary>
        public void Clear() { _chosen = false; Target = -1; Waiting = false; _past = float.MinValue; }

        /// <summary>Leave this stop and make for the one after it.</summary>
        public void DriveOn() { _chosen = false; Waiting = false; }

        /// <summary>The top speed Clunky Auto may ask for now, m/s.</summary>
        /// <param name="busAtM">Metres along the route.</param>
        /// <param name="stops">The stops' distances along the route, in order.</param>
        /// <param name="onRoad">A bus that is off the road cannot reach a stop by itself: it stands.</param>
        public float Cap(float busAtM, float speedMps, IReadOnlyList<float> stops, Func<int, bool> served, bool onRoad = true)
        {
            float speed = Math.Max(0f, speedMps);
            if (Target >= stops.Count) Clear();                         // another road's stops: nothing chosen on the old one holds
            if (!onRoad || float.IsNaN(busAtM)) { Waiting = speed < StoodMps; return 0f; }
            if (!_chosen)
            {
                _chosen = true; Target = -1;
                float halt = speed * speed / (2f * MaxBrakeMps2);
                for (int i = 0; i < stops.Count; i++)
                {
                    if (served(i) || stops[i] <= _past || stops[i] + DemoShift.DockDistanceM - busAtM < halt) continue;
                    Target = i; _past = stops[i]; break;
                }
            }
            float left = Target < 0 ? 0f : stops[Target] - busAtM;
            if (left <= ArriveM) { Waiting = speed < StoodMps; return 0f; }
            Waiting = false;
            return Math.Max(CreepMps, (float)Math.Sqrt(2f * BrakeMps2 * left));
        }
    }
}
