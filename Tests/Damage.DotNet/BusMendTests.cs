using NUnit.Framework;
using TerribleTransit.Sim;

public class BusMendTests
{
    [Test]
    public void MendTakesWearOffAWorkingSystemButNotABrokenOne()
    {
        var damage = new BusDamage();
        damage.Strain(BusSystem.Engine, 50f);
        damage.Mend(BusSystem.Engine, 30f);
        Assert.AreEqual(20f, damage.Wear(BusSystem.Engine));
        damage.Mend(BusSystem.Engine, 0f);
        damage.Mend(BusSystem.Engine, -5f);
        damage.Mend(BusSystem.Engine, float.NaN);
        Assert.AreEqual(20f, damage.Wear(BusSystem.Engine));

        damage.Strain(BusSystem.Brakes, BusDamage.FailAt);
        damage.Mend(BusSystem.Brakes, 30f);
        Assert.IsTrue(damage.IsFailed(BusSystem.Brakes));
        Assert.AreEqual(BusDamage.FailAt, damage.Wear(BusSystem.Brakes), "a broken system needs a repair, not a top-up");
        damage.Mend(BusSystem.Brakes, BusDamage.FailAt);
        Assert.IsFalse(damage.IsFailed(BusSystem.Brakes), "taking all of it off is a repair");
    }
}
