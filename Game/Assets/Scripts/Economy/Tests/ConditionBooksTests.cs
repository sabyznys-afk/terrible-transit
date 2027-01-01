using NUnit.Framework;

namespace TerribleTransit.Economy.Tests
{
    public class ConditionBooksTests
    {
        [Test] public void A_Bus_Keeps_Its_Litter_And_Wear_Through_A_Save()
        {
            var books = new BusConditions();
            var bus = books.Of("city");
            bus.SetWear(2, 33.5f); bus.LeaveLitter(14);
            Assert.AreEqual(2, bus.LitterCount);
            Assert.IsTrue(BusConditions.TryParse(books.Write(), out var back));
            Assert.AreEqual(33.5f, back.Of("city").Wear(2), 0.001f);
            Assert.AreEqual(bus.Litter, back.Of("city").Litter);
            Assert.AreEqual(0, back.Of("coach").LitterCount, "a bus never used is clean");
        }

        [Test] public void A_Damaged_Field_Is_Refused_As_A_Whole()
        {
            foreach (var text in new[] { null, "", "2|city:0:0,0,0,0,0", "1|city:64:0,0,0,0,0", "1|city:0:0,0,0,0", "1|city:0:0,0,0,0,101", "1|city:0:0,0,0,0,NaN", "1|:0:0,0,0,0,0", "1|a:0:0,0,0,0,0;a:0:0,0,0,0,0" })
                Assert.IsFalse(BusConditions.TryParse(text, out _), "accepted: " + text);
            Assert.IsTrue(BusConditions.TryParse("1|", out _));
        }

        [Test] public void Litter_Follows_The_Load_And_Stops_At_The_Spots_There_Are()
        {
            var bus = new BusCondition();
            bus.LeaveLitter(0);
            Assert.AreEqual(0, bus.LitterCount);
            bus.LeaveLitter(1);
            Assert.AreEqual(1, bus.LitterCount, "any load leaves something");
            bus.LeaveLitter(1000);
            Assert.AreEqual(BusCondition.LitterSpots, bus.LitterCount);
            for (int i = 0; i < BusCondition.LitterSpots; i++) bus.Pick(i);
            Assert.AreEqual(0, bus.LitterCount);
        }

        [Test] public void Carried_Wear_Is_Never_A_Breakdown_And_A_Small_One_Is_No_Fault()
        {
            var bus = new BusCondition();
            bus.SetWear(0, 100f);
            Assert.AreEqual(BusCondition.CarriedWearMax, bus.Wear(0));
            bus.SetWear(1, BusCondition.FaultAt - 1f);
            Assert.IsFalse(bus.Faulty(1)); Assert.AreEqual(0, bus.FixCost(1));
            bus.SetWear(1, 40f);
            Assert.IsTrue(bus.Faulty(1)); Assert.AreEqual(BusCondition.CostFor(40), bus.FixCost(1));
            Assert.AreEqual(63, BusCondition.CostFor(40));
        }
    }
}
