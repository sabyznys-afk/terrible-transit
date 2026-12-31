using UnityEngine;

namespace TerribleTransit.Game
{
    public sealed partial class BusSuspension
    {
        /// <summary>The tilt to put on top of the bus's pose.</summary>
        public Quaternion Tilt => Quaternion.Euler(ShownPitch, 0f, ShownRoll);
    }
}
