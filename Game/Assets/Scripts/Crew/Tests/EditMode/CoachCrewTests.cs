using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Crew.Tests
{
    /// <summary>The regional coach: the shared body checks, and its size between the minibus and the highway coach.</summary>
    public class RegionalCoachCrewTests : OwnBodyCrewTests
    {
        protected override string LayoutFile => "regional_coach_layout.json";

        [Test] public void It_Is_A_Mid_Length_Coach_With_A_Raised_Floor()
        {
            var city = Layout("city_bus_layout.json");
            Assert.Greater(L.halfLength, Layout("minibus_layout.json").halfLength);
            Assert.Less(L.halfLength, city.halfLength);
            Assert.Greater(L.floorY, city.floorY + 0.3f, "luggage hold under the floor");
            Assert.AreEqual(16, L.seats.Length);
        }
    }

    /// <summary>The highway coach: the shared body checks, a higher floor than the regional coach and more seats than any other bus.</summary>
    public class HighwayCoachCrewTests : OwnBodyCrewTests
    {
        protected override string LayoutFile => "highway_coach_layout.json";

        [Test] public void It_Is_The_High_Floor_Long_Distance_Coach()
        {
            Assert.Greater(L.floorY, Layout("regional_coach_layout.json").floorY + 0.3f, "a deeper luggage hold");
            Assert.Greater(L.halfLength, Layout("regional_coach_layout.json").halfLength);
            Assert.AreEqual(26, L.seats.Length);
            Assert.Greater(L.seats.Length, Layout("city_bus_layout.json").seats.Length);
        }
    }
}
