using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Sim;

namespace TerribleTransit.Stations.Tests
{
    /// <summary>B06: Mechanic station hooks into the Sim BusDamage model.</summary>
    public class MechanicLogicBusDamageTests
    {
        [Test] public void Mechanic_Repairs_Each_Failed_System_When_Stopped()
        {
            var m = new MechanicLogic(); var d = new BusDamage();
            for (int i = 0; i < 12; i++) d.Collision(1f, 1);
            for (int i = 0; i < BusDamage.SystemCount; i++)
            {
                var s = (BusSystem)i; Assert.IsTrue(d.IsFailed(s), s.ToString());
                Assert.AreEqual(ErrorCode.Denied, m.RepairSystem(d, s, 4f).Code);
                Assert.IsTrue(m.RepairSystem(d, s, 0f).IsOk); Assert.IsFalse(d.IsFailed(s));
                Assert.AreEqual(ErrorCode.InvalidState, m.RepairSystem(d, s, 0f).Code);
            }
            Assert.AreEqual(ErrorCode.InvalidArgument, m.RepairSystem(null, BusSystem.Engine, 0f).Code);
        }

        [Test] public void Overheating_Feeds_Engine_Wear_And_Power_Cap_Combines()
        {
            var m = new MechanicLogic(); var d = new BusDamage();
            m.Fault(MechanicFault.Overheat); Assert.IsTrue(m.Overheating);
            for (int i = 0; i < 40; i++) m.FeedDamage(d, 1f, null);
            Assert.AreEqual(60f, d.Wear(BusSystem.Engine), 1e-3f); Assert.IsTrue(d.IsFailed(BusSystem.Engine));
            Assert.AreEqual(m.PowerFactor * 0.5f, m.CombinedPowerFactor(d), 1e-6f);
            Assert.AreEqual(m.PowerFactor, m.CombinedPowerFactor(null), 1e-6f);
        }
    }
}
