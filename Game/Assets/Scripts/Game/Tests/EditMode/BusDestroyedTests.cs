using NUnit.Framework;
using TerribleTransit.Levels;
using TerribleTransit.Sim;
using TerribleTransit.Stations;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>B06: the level rule BusDestroyed is fed the bus's real health, which driving abuse can take to zero.</summary>
    public class BusDestroyedTests
    {
        static float GrindTheKerb(BusDamage damage, int scrapes)
        {
            var wear = new Breakdowns(damage, 1UL, 500f, planned: false);
            for (int i = 0; i < scrapes; i++) wear.Tick(Breakdowns.ScrapeGapSec + 0.01f, 10f, 0f, true, 1, DoorState.Closed);
            return BusWreck.Health01(damage);
        }

        static LevelStatus Judge(float health)
        {
            var run = new LevelRun(LevelRules.For(1, 1));
            var input = LevelInput.Healthy(0.02f); input.BusHealth01 = health;
            return run.Step(input);
        }

        [Test] public void A_Few_Scrapes_Hurt_But_Do_Not_End_The_Level()
        {
            float health = GrindTheKerb(new BusDamage(), 5);
            Assert.Less(health, 1f); Assert.Greater(health, 0f);
            Assert.AreEqual(LevelStatus.Running, Judge(health));
        }

        [Test] public void Grinding_On_Without_A_Repair_Destroys_The_Bus_And_Fails_The_Level()
        {
            float health = GrindTheKerb(new BusDamage(), 25);
            Assert.AreEqual(0f, health);
            Assert.AreEqual(LevelStatus.Failed, Judge(health));
        }
    }
}
