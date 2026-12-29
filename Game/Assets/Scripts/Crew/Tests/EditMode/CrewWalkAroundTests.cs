using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Crew.Tests
{
    /// <summary>On foot around a standing bus, and the sprint (DR-0024). City layout.</summary>
    public class CrewWalkAroundTests : CrewTestBase
    {
        static CrewDoors FrontOpen => CrewDoors.Stopped(true);
        float SideNear => L.halfWidth + World.Tuning.WallThickness + L.crewRadius;
        float SideFar => L.halfWidth + World.Tuning.WallThickness + World.Tuning.KerbDepth - L.crewRadius;
        float EndNear => L.halfLength + World.Tuning.WallThickness + L.crewRadius;
        float EndFar => L.halfLength + World.Tuning.WallThickness + World.Tuning.KerbDepth - L.crewRadius;

        void Leg(float x, float z, float seconds)
        {
            Move(0, x, z);
            for (int n = (int)(seconds / Dt); n > 0; n--) { Step(Dt, FrontOpen); AssertNoOverlap(FrontOpen, "walking round"); }
        }

        [Test] public void A_Standing_Bus_Can_Be_Walked_All_The_Way_Round()
        {
            Put(0, SideFar - 0.1f, L.doors[0].z);
            Leg(0f, -1f, 10f); Assert.AreEqual(-EndFar, Crew[0].Z, 0.02f, "behind it");
            Leg(-1f, 0f, 4f); Assert.AreEqual(-SideFar, Crew[0].X, 0.02f, "round the back to the road side");
            Assert.IsTrue(World.IsOutside(Crew[0])); Assert.AreEqual(0f, World.FeetY(Crew[0]), "on the ground");
            Leg(0f, 1f, 11f); Assert.AreEqual(EndFar, Crew[0].Z, 0.02f, "in front of it");
            Leg(1f, 0f, 4f); Assert.AreEqual(SideFar, Crew[0].X, 0.02f, "and back to the kerb side");
            Assert.IsTrue(World.IsOutside(Crew[0]));
        }

        [Test] public void The_Hull_Is_Solid_From_Outside()
        {
            Put(0, -SideFar, 0f); Leg(1f, 0f, 2f);
            Assert.AreEqual(-SideNear, Crew[0].X, 0.02f, "no way in through the left wall");
            Put(0, 0f, -EndFar); Leg(0f, 1f, 2f);
            Assert.AreEqual(-EndNear, Crew[0].Z, 0.02f, "nor the back");
            Put(0, 0f, EndFar); Leg(0f, -1f, 2f);
            Assert.AreEqual(EndNear, Crew[0].Z, 0.02f, "nor the front");
        }

        [Test] public void A_Bus_That_Moves_Off_Takes_Everybody_Back_Inside()
        {
            foreach (var (x, z) in new[] { (-1.8f, 0f), (0f, -7.8f), (0f, 7.8f) })
            {
                Put(0, x, z); Move(0, 0f, 0f); Step(Dt, CrewDoors.Moving);
                Assert.IsFalse(World.IsOutside(Crew[0]), "from " + x + ", " + z);
                AssertNoOverlap(CrewDoors.Moving, "put back");
            }
        }

        [Test] public void The_Driver_Can_Be_Reached_From_The_Far_Side_Of_The_Bus()
        {
            Put(0, -SideFar, -3f);
            var path = new List<CrewWaypoint>();
            Assert.IsTrue(World.TryGetStationStand(StationId.Driver, out var level, out float x, out float z));
            Assert.IsTrue(Finder.TryFindPath(Crew, Crew.Length, 0, level, x, z, L.zoneRadius, FrontOpen, true, path), "a way in");
            Assert.IsTrue(Follow(0, path, FrontOpen), "stuck");
            Assert.IsTrue(World.CanUseStation(Crew[0], StationId.Driver));
        }

        [Test] public void Sprinting_Is_Faster_Than_Walking()
        {
            Put(0, -SideFar, -6f);
            Inputs[0] = new CrewInput { MoveZ = 1f }; Run(2f, FrontOpen);
            float walked = Crew[0].Z + 6f;
            Put(0, -SideFar, -6f);
            Inputs[0] = new CrewInput { MoveZ = 1f, Sprint = true }; Run(2f, FrontOpen);
            Assert.AreEqual(2f * World.Tuning.WalkSpeed, walked, 0.1f);
            Assert.AreEqual(2f * World.Tuning.SprintSpeed, Crew[0].Z + 6f, 0.1f);
            Assert.Greater(World.Tuning.SprintSpeed, World.Tuning.WalkSpeed * 1.5f);
        }
    }
}
