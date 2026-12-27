using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// How one kind of passenger carries themselves. All twelve share the fifteen retargeted clips; this sets them apart on top:
    /// how fast they go about the bus, how far they lean, where they look and how wide they hold their arms. Presentation only:
    /// the simulation's timings do not change. The numbers are design choices, not measurements, and await the owner's eye.
    /// </summary>
    public readonly struct PassengerGait
    {
        /// <summary>Walking speed as a share of the common one.</summary>
        public readonly float Pace;
        /// <summary>Degrees: forward lean of the back, chin down, arms held away from the body.</summary>
        public readonly float Lean, HeadTilt, ArmsOut;
        public PassengerGait(float pace, float lean, float headTilt, float armsOut) { Pace = pace; Lean = lean; HeadTilt = headTilt; ArmsOut = armsOut; }

        static readonly PassengerGait Common = new PassengerGait(1f, 0f, 0f, 0f);
        static readonly Dictionary<string, PassengerGait> Kinds = new Dictionary<string, PassengerGait>
        {
            { "carl", new PassengerGait(0.95f, 4f, 0f, 6f) },
            { "gertrude", new PassengerGait(0.72f, 16f, -6f, 0f) },
            { "zed", new PassengerGait(1.12f, -3f, 9f, 3f) },
            { "brad", new PassengerGait(1.05f, -6f, -4f, 12f) },
            { "stan", new PassengerGait(0.9f, 8f, 6f, 2f) },
            { "sally", new PassengerGait(0.86f, 10f, 12f, 1f) },
            { "chad", new PassengerGait(1.08f, -9f, -8f, 16f) },
            { "karen", new PassengerGait(1.2f, -2f, -11f, 8f) },
            { "ron_and_rhonda", new PassengerGait(0.88f, 2f, -2f, 10f) },
            { "tina", new PassengerGait(1.15f, 5f, -3f, 14f) },
            { "ian", new PassengerGait(1.18f, -1f, 3f, 9f) },
            { "sid", new PassengerGait(0.8f, 12f, 14f, 4f) },
        };

        public static PassengerGait For(string archetype) => archetype != null && Kinds.TryGetValue(archetype, out var g) ? g : Common;

        /// <summary>
        /// Ground speed in m/s that the shared walk clip is made for on this body: the planted foot travels 1.66 m/s per unit of
        /// humanoid scale (measured in the editor on all twenty figures, 1.20 to 1.65 m/s).
        /// </summary>
        public static float ClipGroundSpeed(Animator animator) => animator != null && animator.humanScale > 0.1f ? 1.66f * animator.humanScale : 1.5f;
    }
}
