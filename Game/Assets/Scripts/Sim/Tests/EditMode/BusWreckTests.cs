using NUnit.Framework;

namespace TerribleTransit.Sim.Tests
{
    /// <summary>How hurt the bus looks: health from the damage model, the three thresholds and their hysteresis. Numbers are first-pass tuning.</summary>
    public class BusWreckTests
    {
        [Test] public void New_Bus_Is_Healthy_And_Clean()
        {
            Assert.AreEqual(1f, BusWreck.Health01(new BusDamage()), 1e-6f);
            Assert.AreEqual(1f, BusWreck.Health01(null));
            Assert.AreEqual(BusWreckState.Clean, new BusWreck().State);
        }

        [Test] public void Thresholds_Classify_Without_Memory()
        {
            Assert.AreEqual(BusWreckState.Clean, BusWreck.Classify(1f));
            Assert.AreEqual(BusWreckState.Clean, BusWreck.Classify(0.95f));
            Assert.AreEqual(BusWreckState.Light, BusWreck.Classify(BusWreck.LightAt));
            Assert.AreEqual(BusWreckState.Light, BusWreck.Classify(0.80f));
            Assert.AreEqual(BusWreckState.Heavy, BusWreck.Classify(BusWreck.HeavyAt));
            Assert.AreEqual(BusWreckState.Heavy, BusWreck.Classify(0.50f));
            Assert.AreEqual(BusWreckState.Wrecked, BusWreck.Classify(BusWreck.WreckedAt));
            Assert.AreEqual(BusWreckState.Wrecked, BusWreck.Classify(0f));
            Assert.Less(BusWreck.WreckedAt, BusWreck.HeavyAt); Assert.Less(BusWreck.HeavyAt, BusWreck.LightAt);
        }

        [Test] public void Health_Follows_Wear_And_Failed_Systems()
        {
            var d = new BusDamage();
            d.Collision(1f, 1);                                           // wear 55 over five systems = 11 %
            Assert.AreEqual(0.89f, BusWreck.Health01(d), 1e-4f);
            Assert.AreEqual(BusWreckState.Light, BusWreck.Classify(BusWreck.Health01(d)));
            d.Collision(1f, 1); d.Collision(1f, 1);                       // the lights fail on the third
            Assert.IsTrue(d.IsFailed(BusSystem.Lights));
            float health = BusWreck.Health01(d);
            Assert.AreEqual(1f - (d.Wear(BusSystem.Engine) + d.Wear(BusSystem.Tyres) + d.Wear(BusSystem.Brakes) + d.Wear(BusSystem.Door) + d.Wear(BusSystem.Lights)) / 500f - BusWreck.FailedPenalty, health, 1e-4f);
            Assert.AreEqual(BusWreckState.Heavy, BusWreck.Classify(health));
        }

        [Test] public void A_Repair_Makes_The_Bus_Whole_Again()
        {
            var d = new BusDamage(); for (int i = 0; i < 6; i++) d.Collision(1f, -1);
            Assert.AreEqual(BusWreckState.Wrecked, BusWreck.Classify(BusWreck.Health01(d)));
            d.RepairAll(0f);
            Assert.AreEqual(1f, BusWreck.Health01(d), 1e-6f);
        }

        [Test] public void Health_Stays_Between_Zero_And_One()
        {
            var d = new BusDamage(); for (int i = 0; i < 40; i++) d.Collision(1f, 1);
            Assert.GreaterOrEqual(BusWreck.Health01(d), 0f); Assert.LessOrEqual(BusWreck.Health01(d), 1f);
            Assert.AreEqual(0f, BusWreck.HealthFromHits(50)); Assert.AreEqual(1f, BusWreck.HealthFromHits(-3));
        }

        [Test] public void A_Client_Estimates_From_Road_Hits()
        {
            Assert.AreEqual(1f, BusWreck.HealthFromHits(0)); Assert.AreEqual(0.9f, BusWreck.HealthFromHits(1), 1e-6f);
            Assert.AreEqual(BusWreckState.Light, BusWreck.Classify(BusWreck.HealthFromHits(1)));
            Assert.AreEqual(BusWreckState.Heavy, BusWreck.Classify(BusWreck.HealthFromHits(3)));
            Assert.AreEqual(BusWreckState.Wrecked, BusWreck.Classify(BusWreck.HealthFromHits(6)));
        }

        [Test] public void Worse_Shows_At_Once_And_Can_Skip_States()
        {
            var w = new BusWreck();
            Assert.AreEqual(BusWreckState.Light, w.Update(0.90f));
            Assert.AreEqual(BusWreckState.Wrecked, w.Update(0.30f));
        }

        [Test] public void Better_Waits_For_The_Hysteresis()
        {
            var w = new BusWreck();
            w.Update(BusWreck.HeavyAt - 0.01f); Assert.AreEqual(BusWreckState.Heavy, w.State);
            Assert.AreEqual(BusWreckState.Heavy, w.Update(BusWreck.HeavyAt + 0.01f), "just above the threshold: still heavy");
            Assert.AreEqual(BusWreckState.Heavy, w.Update(BusWreck.HeavyAt + BusWreck.Hysteresis - 0.005f));
            Assert.AreEqual(BusWreckState.Light, w.Update(BusWreck.HeavyAt + BusWreck.Hysteresis + 0.001f));
            Assert.AreEqual(BusWreckState.Light, w.Update(BusWreck.LightAt + 0.01f), "light too has its margin");
            Assert.AreEqual(BusWreckState.Clean, w.Update(BusWreck.LightAt + BusWreck.Hysteresis + 0.001f));
        }

        [Test] public void A_Bus_On_The_Edge_Does_Not_Flicker()
        {
            var w = new BusWreck(); int changes = 0; var last = w.State;
            for (int i = 0; i < 200; i++)
            {
                var s = w.Update(BusWreck.HeavyAt + (i % 2 == 0 ? -0.012f : 0.012f));
                if (s != last) { changes++; last = s; }
            }
            Assert.LessOrEqual(changes, 2, "enters the state once (Clean to Light to Heavy) and stays");
            Assert.AreEqual(BusWreckState.Heavy, w.State);
        }

        [Test] public void Reset_And_Bad_Input()
        {
            var w = new BusWreck(); w.Update(0.1f); Assert.AreEqual(BusWreckState.Wrecked, w.State);
            w.Update(float.NaN); Assert.AreEqual(BusWreckState.Wrecked, w.State, "NaN is ignored");
            w.Reset(); Assert.AreEqual(BusWreckState.Clean, w.State);
            w.Update(5f); Assert.AreEqual(BusWreckState.Clean, w.State);
            w.Update(-5f); Assert.AreEqual(BusWreckState.Wrecked, w.State);
        }
    }
}
