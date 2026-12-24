using System.Collections.Generic;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A standing passenger in a crew member's way (A03). Walking into one first stops that part of the step, so a player slides
    /// round them; leaning on for <see cref="ShoveAfterSec"/> squeezes past at <see cref="ShoveSpeed"/>. Solid to the touch but
    /// never a wall: a full aisle cannot shut anybody out of a station. Every number is an UNPLAYED guess.
    /// </summary>
    public static class CrowdBump
    {
        /// <summary>Centre to centre distance at which a crew member and a passenger touch.</summary>
        public const float ReachM = 0.5f;
        public const float ShoveAfterSec = 0.4f;
        /// <summary>Share of the walking speed while squeezing past.</summary>
        public const float ShoveSpeed = 0.35f;

        /// <summary>Change one crew member's wished move (bus-local). <paramref name="leaning"/> is their own timer, kept by the caller.</summary>
        public static void Filter(ref float moveX, ref float moveZ, float x, float z, IReadOnlyList<(float x, float z)> riders, ref float leaning, float dt)
        {
            float mx = moveX, mz = moveZ; bool touching = false;
            for (int i = 0; riders != null && i < riders.Count; i++)
            {
                float dx = riders[i].x - x, dz = riders[i].z - z, d2 = dx * dx + dz * dz;
                if (d2 >= ReachM * ReachM || d2 < 1e-6f || moveX * dx + moveZ * dz <= 0f) continue;     // out of reach, or walking away
                touching = true;
                float along = (mx * dx + mz * dz) / d2;
                if (along > 0f) { mx -= along * dx; mz -= along * dz; }
            }
            if (!touching) { leaning = 0f; return; }
            leaning += dt;
            if (leaning >= ShoveAfterSec) { moveX *= ShoveSpeed; moveZ *= ShoveSpeed; }
            else { moveX = mx; moveZ = mz; }
        }
    }
}
