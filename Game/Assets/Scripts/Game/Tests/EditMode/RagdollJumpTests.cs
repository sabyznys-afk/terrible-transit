using NUnit.Framework;
using UnityEngine;

namespace TerribleTransit.Game.EditModeTests
{
    public sealed class RagdollJumpTests
    {
        const float Step = 1f / 50f;

        // built by hand: Quaternion.Euler needs the engine, and this test also runs without it
        static Quaternion Turn(Vector3 axis, float degrees)
        {
            float half = degrees * Mathf.Deg2Rad * 0.5f, s = Mathf.Sin(half);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(half));
        }

        // the bus put back on the road (or a resync) is not driving: the cabin shell must jump there, not sweep the passengers along
        [Test] public void A_Jump_Of_The_Bus_Is_Told_Apart_From_Driving()
        {
            var at = new Vector3(10f, 0f, 20f); var level = new Quaternion(0f, 0f, 0f, 1f);
            Assert.IsFalse(RagdollWorld.IsJump(at, level, at + new Vector3(0f, 0f, 0.6f), level, Step), "30 m/s is driving");
            Assert.IsFalse(RagdollWorld.IsJump(at, level, at, Turn(Vector3.up, 3f), Step), "a sharp corner is driving");
            Assert.IsTrue(RagdollWorld.IsJump(at, level, at + new Vector3(8f, 0f, 0f), level, Step), "moved 8 m in one step");
            Assert.IsTrue(RagdollWorld.IsJump(at, Turn(Vector3.forward, 90f), at, level, Step), "set upright on the spot");
        }
    }
}
