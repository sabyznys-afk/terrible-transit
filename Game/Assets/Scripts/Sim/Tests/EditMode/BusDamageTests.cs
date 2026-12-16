using System.Collections.Generic;
using NUnit.Framework;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>B06: bus damage / mechanical failure model. Concrete numbers, each failure effect, each repair.</summary>
    public class BusDamageTests
    {
        [Test] public void Healthy_Bus_Has_Identity_Modifiers()
        {
            var m = new BusDamage().Modifiers;
            Assert.AreEqual(1f, m.BrakeFactor); Assert.AreEqual(1f, m.EnginePowerCap); Assert.AreEqual(0f, m.SteeringBias);
            Assert.IsFalse(m.DoorJammed); Assert.IsFalse(m.LightsOut);
        }

        [Test] public void Pothole_And_Collision_Add_Concrete_Wear()
        {
            var d = new BusDamage();
            d.Pothole(0.5f, 1);
            Assert.AreEqual(4f, d.Wear(BusSystem.Tyres), 1e-4f); Assert.AreEqual(1f, d.Wear(BusSystem.Brakes), 1e-4f); Assert.AreEqual(1.5f, d.Wear(BusSystem.Lights), 1e-4f);
            Assert.AreEqual(0f, d.Wear(BusSystem.Engine)); Assert.AreEqual(0f, d.Wear(BusSystem.Door));
            d.Collision(1f, -1);
            Assert.AreEqual(14f, d.Wear(BusSystem.Tyres), 1e-4f); Assert.AreEqual(6f, d.Wear(BusSystem.Brakes), 1e-4f); Assert.AreEqual(15f, d.Wear(BusSystem.Door), 1e-4f);
            Assert.AreEqual(21.5f, d.Wear(BusSystem.Lights), 1e-4f); Assert.AreEqual(5f, d.Wear(BusSystem.Engine), 1e-4f);
            Assert.IsFalse(d.AnyFailed);
        }

        [Test] public void Bad_Input_Is_Ignored()
        {
            var d = new BusDamage();
            d.Pothole(float.NaN, 1); d.Collision(-3f, 1); d.EngineStress(float.NaN, true, true); d.EngineStress(-1f, true, true); d.EngineStress(float.PositiveInfinity, true, true);
            for (int i = 0; i < BusDamage.SystemCount; i++) Assert.AreEqual(0f, d.Wear((BusSystem)i));
            d.Collision(50f, 1); Assert.AreEqual(BusDamage.CollisionLights, d.Wear(BusSystem.Lights), 1e-4f, "severity clamped to 1");
        }

        [Test] public void Lights_Fail_After_3_Full_Collisions_And_Door_After_4()
        {
            var d = new BusDamage(); var failed = new List<BusSystem>(); d.Failed += failed.Add;
            d.Collision(1f, 1); d.Collision(1f, 1); Assert.IsFalse(d.IsFailed(BusSystem.Lights));
            d.Collision(1f, 1); Assert.IsTrue(d.IsFailed(BusSystem.Lights)); Assert.IsTrue(d.Modifiers.LightsOut); Assert.IsFalse(d.Modifiers.DoorJammed);
            d.Collision(1f, 1); Assert.IsTrue(d.IsFailed(BusSystem.Door)); Assert.IsTrue(d.Modifiers.DoorJammed);
            CollectionAssert.AreEqual(new[] { BusSystem.Lights, BusSystem.Door }, failed, "each failure raised once");
            d.Collision(1f, 1); Assert.AreEqual(2, failed.Count, "latched, not re-raised"); Assert.AreEqual(BusDamage.WearMax, d.Wear(BusSystem.Lights));
        }

        [Test] public void Flat_Tyre_Pulls_Toward_The_Damaged_Side()
        {
            var d = new BusDamage();
            for (int i = 0; i < 7; i++) d.Pothole(1f, -1);
            Assert.AreEqual(56f, d.Wear(BusSystem.Tyres), 1e-4f); Assert.AreEqual(0f, d.Modifiers.SteeringBias);
            d.Pothole(1f, -1);
            Assert.IsTrue(d.IsFailed(BusSystem.Tyres)); Assert.AreEqual(-0.08f, d.Modifiers.SteeringBias, 1e-6f, "left pothole pulls left");
            d.Pothole(0.1f, 1); Assert.AreEqual(0.08f, d.Modifiers.SteeringBias, 1e-6f, "latest damage side decides the pull");
        }

        [Test] public void Brake_Fade_After_Brake_Wear_Reaches_60()
        {
            var d = new BusDamage();
            for (int i = 0; i < 11; i++) d.Collision(1f, 1);
            Assert.AreEqual(55f, d.Wear(BusSystem.Brakes), 1e-4f); Assert.AreEqual(1f, d.Modifiers.BrakeFactor);
            d.Collision(1f, 1);
            Assert.IsTrue(d.IsFailed(BusSystem.Brakes)); Assert.AreEqual(0.6f, d.Modifiers.BrakeFactor, 1e-6f);
        }

        [Test] public void Overheating_40s_Caps_Engine_Power_At_Half()
        {
            var d = new BusDamage();
            for (int i = 0; i < 79; i++) d.EngineStress(0.5f, true, false);
            Assert.AreEqual(59.25f, d.Wear(BusSystem.Engine), 1e-3f); Assert.AreEqual(1f, d.Modifiers.EnginePowerCap);
            d.EngineStress(0.5f, true, false);
            Assert.IsTrue(d.IsFailed(BusSystem.Engine)); Assert.AreEqual(0.5f, d.Modifiers.EnginePowerCap, 1e-6f);
        }

        [Test] public void OverRev_30s_Or_20_Stalls_Fail_The_Engine()
        {
            var a = new BusDamage(); for (int i = 0; i < 60; i++) a.EngineStress(0.5f, false, true);
            Assert.AreEqual(60f, a.Wear(BusSystem.Engine), 1e-3f); Assert.IsTrue(a.IsFailed(BusSystem.Engine));
            var b = new BusDamage(); for (int i = 0; i < 19; i++) b.Stall();
            Assert.AreEqual(57f, b.Wear(BusSystem.Engine), 1e-4f); Assert.IsFalse(b.IsFailed(BusSystem.Engine));
            b.Stall(); Assert.IsTrue(b.IsFailed(BusSystem.Engine)); Assert.AreEqual(0.5f, b.Modifiers.EnginePowerCap);
        }

        [Test] public void Observe_Counts_DriveTrain_Stalls_Once()
        {
            var dt = new DriveTrain(new TransmissionSpec()); var d = new BusDamage();
            d.Observe(0.1f, dt, false); d.Observe(0.1f, dt, false);
            Assert.AreEqual(dt.OverRev ? 0.4f : 0f, d.Wear(BusSystem.Engine), 1e-4f, "no stalls happened, only over-rev time if any");
            d.Observe(1f, null, true); Assert.AreEqual(dt.OverRev ? 0.4f : 0f, d.Wear(BusSystem.Engine), 1e-4f, "null drivetrain ignored");
        }

        [Test] public void Each_Failure_Is_Repairable_Only_When_Stopped()
        {
            var d = new BusDamage(); var repaired = new List<BusSystem>(); d.Repaired += repaired.Add;
            for (int i = 0; i < 12; i++) d.Collision(1f, -1);   // fails Lights, Door, Tyres, Brakes
            for (int i = 0; i < 40; i++) d.Stall();                // and Engine
            for (int i = 0; i < BusDamage.SystemCount; i++) Assert.IsTrue(d.IsFailed((BusSystem)i), ((BusSystem)i).ToString());
            for (int i = 0; i < BusDamage.SystemCount; i++)
            {
                var s = (BusSystem)i;
                Assert.IsFalse(d.Repair(s, 3f), "denied while moving"); Assert.IsFalse(d.Repair(s, float.NaN)); Assert.IsTrue(d.IsFailed(s));
                Assert.IsTrue(d.Repair(s, 0f)); Assert.IsFalse(d.IsFailed(s)); Assert.AreEqual(0f, d.Wear(s));
                Assert.IsFalse(d.Repair(s, 0f), "nothing left to repair");
            }
            Assert.AreEqual(5, repaired.Count); Assert.IsFalse(d.AnyFailed);
            var m = d.Modifiers; Assert.AreEqual(1f, m.BrakeFactor); Assert.AreEqual(1f, m.EnginePowerCap); Assert.AreEqual(0f, m.SteeringBias); Assert.IsFalse(m.DoorJammed); Assert.IsFalse(m.LightsOut);
        }

        [Test] public void RepairAll_Counts_Systems_With_Wear()
        {
            var d = new BusDamage(); d.Pothole(1f, 1);
            Assert.AreEqual(0, d.RepairAll(5f)); Assert.AreEqual(3, d.RepairAll(0.2f)); Assert.AreEqual(0, d.RepairAll(0f));
        }

        [Test] public void Deterministic_Same_Events_Same_State()
        {
            BusDamage Run()
            {
                var d = new BusDamage();
                for (int i = 0; i < 500; i++)
                {
                    if (i % 7 == 0) d.Pothole((i % 10) / 10f, i % 2 == 0 ? 1 : -1);
                    if (i % 41 == 0) d.Collision(0.3f, -1);
                    d.EngineStress(1f / 60f, i % 3 == 0, i % 5 == 0);
                    if (i % 97 == 0) d.Stall();
                }
                return d;
            }
            var a = Run(); var b = Run();
            for (int i = 0; i < BusDamage.SystemCount; i++) { Assert.AreEqual(a.Wear((BusSystem)i), b.Wear((BusSystem)i)); Assert.AreEqual(a.IsFailed((BusSystem)i), b.IsFailed((BusSystem)i)); }
            Assert.AreEqual(a.Modifiers.SteeringBias, b.Modifiers.SteeringBias);
        }
    }
}
