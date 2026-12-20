using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Crew.Tests
{
    /// <summary>The party bus: the shared body checks, and a short row of seats round an open middle.</summary>
    public class PartyBusCrewTests : OwnBodyCrewTests
    {
        protected override string LayoutFile => "party_bus_layout.json";

        [Test] public void The_Middle_Is_Left_Open_For_Dancing()
        {
            Assert.AreEqual(Layout("city_bus_layout.json").floorY, L.floorY, 0.001f, "low floor");
            Assert.AreEqual(10, L.seats.Length);
            foreach (var seat in L.seats) Assert.IsTrue(seat.z >= 2f || seat.z <= -2.25f, "a seat on the dance floor at z " + seat.z);
        }
    }
}
