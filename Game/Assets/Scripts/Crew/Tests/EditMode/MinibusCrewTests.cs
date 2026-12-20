using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Crew.Tests
{
    /// <summary>The minibus: the shared body checks, and that it is the small one.</summary>
    public class MinibusCrewTests : OwnBodyCrewTests
    {
        protected override string LayoutFile => "minibus_layout.json";

        [Test] public void It_Is_Clearly_Shorter_And_Narrower_Than_The_City_Bus()
        {
            var city = CrewLayoutJson.Parse(Text("city_bus_layout.json"));
            Assert.Less(L.halfLength, 0.6f * city.halfLength);
            Assert.Less(L.halfWidth, city.halfWidth);
            Assert.Less(L.seats.Length, city.seats.Length / 2);
        }
    }
}
