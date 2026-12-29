using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Crew.Tests
{
    /// <summary>Stations, routes, doors and the roof.</summary>
    public class CrewRoutesTests : CrewTestBase
    {
        static readonly CrewDoors Moving = CrewDoors.Moving;
        readonly List<CrewWaypoint> _path = new List<CrewWaypoint>();

        [Test] public void Each_Stand_Point_Is_Free_And_Usable_Only_There_And_On_Its_Level()
        {
            foreach (var id in AllStations)
            {
                PutAtStation(0, id);
                Assert.IsNull(Violation(Crew, 0, Moving), id + " stand point");
                Assert.IsTrue(World.IsWalkable(Crew[0].Level, Crew[0].X, Crew[0].Z, Moving), id.ToString());
                foreach (var other in AllStations) Assert.AreEqual(other == id, World.CanUseStation(Crew[0], other), "at " + id + " using " + other);
                var s = Crew[0];
                s.Level = CrewLevel.Roof; Assert.IsFalse(World.CanUseStation(s, id), "from the roof");
                s = Crew[0]; s.Z += L.zoneRadius + 0.01f; Assert.IsFalse(World.CanUseStation(s, id), "just outside the zone");
                s = Crew[0]; s.Z += L.zoneRadius - 0.01f; Assert.IsTrue(World.CanUseStation(s, id), "just inside the zone");
                s = Crew[0]; s.Active = false; Assert.IsFalse(World.CanUseStation(s, id), "inactive");
            }
        }

        [Test] public void Every_Station_Is_Reachable_From_Every_Other_In_An_Empty_Bus()
        {
            foreach (var from in AllStations)
                foreach (var to in AllStations)
                {
                    if (from == to) continue;
                    PutAtStation(0, from);
                    Assert.IsTrue(Finder.TryFindStationPath(Crew, 8, 0, to, Moving, true, _path), from + " to " + to + ": no route");
                    Assert.IsTrue(Follow(0, _path, Moving), from + " to " + to + ": stuck at " + Crew[0].X + ", " + Crew[0].Z);
                    Assert.IsTrue(World.CanUseStation(Crew[0], to), from + " to " + to);
                }
        }

        [Test] public void Every_Station_Is_Reachable_From_Every_Other_Past_Six_Standing_Colleagues()
        {
            var failed = new List<string>();
            foreach (var from in AllStations)
                foreach (var to in AllStations)
                {
                    if (from == to) continue;
                    Crew = new CrewState[8];
                    PutAtStation(0, from);
                    int slot = 1;
                    foreach (var other in AllStations) if (other != from && other != to) PutAtStation(slot++, other);
                    if (!Finder.TryFindStationPath(Crew, 8, 0, to, Moving, true, _path) || !Follow(0, _path, Moving) || !World.CanUseStation(Crew[0], to))
                        failed.Add(from + " to " + to);
                }
            CollectionAssert.IsEmpty(failed);
        }

        [Test] public void Each_Station_Is_Reachable_From_The_Front_Door_While_The_Other_Seven_Stand()
        {
            var doors = CrewDoors.Stopped(frontOpen: true);
            foreach (var to in AllStations)
            {
                Crew = new CrewState[8];
                int slot = 1;
                foreach (var other in AllStations) if (other != to) PutAtStation(slot++, other);
                Put(0, 1.9f, L.doors[0].z);
                Assert.IsTrue(World.IsOutside(Crew[0]));
                Assert.IsTrue(Finder.TryFindStationPath(Crew, 8, 0, to, doors, true, _path), "no route from the kerb to " + to);
                Assert.IsTrue(Follow(0, _path, doors), "stuck on the way to " + to + " at " + Crew[0].X + ", " + Crew[0].Z);
                Assert.IsTrue(World.CanUseStation(Crew[0], to), to.ToString());
            }
        }

        [Test] public void There_Is_No_Route_Through_A_Closed_Door_Or_A_Plug_In_The_Aisle()
        {
            Put(0, 1.9f, L.doors[0].z);
            Assert.IsFalse(Finder.TryFindStationPath(Crew, 8, 0, StationId.Conductor, CrewDoors.Stopped(), false, _path));
            CollectionAssert.IsEmpty(_path);
            Put(0, 0.42f, 3.95f); Put(1, 0.2f, -3f);   // one person in the 2+1 aisle closes it
            Assert.IsFalse(Finder.TryFindStationPath(Crew, 8, 0, StationId.Mechanic, Moving, true, _path), "plugged aisle");
            Assert.IsTrue(Finder.TryFindStationPath(Crew, 8, 0, StationId.Mechanic, Moving, false, _path), "ignoring crew there is a way");
        }

        [Test] public void The_Roof_Is_Reached_Only_At_The_Hatch()
        {
            Put(0, 0.2f, -3f); Inputs[0].Climb = true; Step(Dt, Moving);
            Assert.AreEqual(CrewLevel.Cabin, Crew[0].Level, "no climbing away from the ladder");

            PutAtStation(0, StationId.RoofOperator); Inputs[0] = default; Step(Dt, Moving);
            Assert.AreEqual(CrewLevel.Cabin, Crew[0].Level);
            Inputs[0].Climb = true; Step(Dt, Moving);
            Assert.AreEqual(CrewLevel.Roof, Crew[0].Level);
            Assert.AreNotEqual(CrewEvents.None, Crew[0].Events & CrewEvents.ClimbedUp);
            Assert.AreEqual(L.roofY, World.FeetY(Crew[0]));
            Assert.IsFalse(World.CanUseStation(Crew[0], StationId.RoofOperator), "the ladder station is in the cabin");
            Run(0.5f, Moving);
            Assert.AreEqual(CrewLevel.Roof, Crew[0].Level, "holding the button does not climb back");

            // guard rails keep the walker on the roof
            var w = L.roofWalk; float r = L.crewRadius;
            Move(0, -1f, 0f); Run(2f, Moving); Assert.AreEqual(w.x0 + r, Crew[0].X, 0.001f);
            Move(0, 0f, -1f); Run(4f, Moving); Assert.AreEqual(w.z0 + r, Crew[0].Z, 0.001f);
            Move(0, 1f, 0f); Run(2f, Moving); Assert.AreEqual(w.x1 - r, Crew[0].X, 0.001f);
            Move(0, 0f, 1f); Run(4f, Moving); Assert.AreEqual(w.z1 - r, Crew[0].Z, 0.001f);
            Run(2f, Moving, 10f, -10f); AssertNoOverlap(Moving, "braking on the roof");
        }

        [Test] public void A_Route_Leads_From_Any_Station_To_The_Roof_Rack_And_Back_Down()
        {
            foreach (var from in AllStations)
            {
                PutAtStation(0, from);
                Assert.IsTrue(Finder.TryFindPath(Crew, 8, 0, CrewLevel.Roof, L.roofWork.x, L.roofWork.z, L.zoneRadius, Moving, true, _path), from + " up");
                Assert.IsTrue(Follow(0, _path, Moving), from + " up: stuck");
                Assert.IsTrue(World.CanUseRoofWork(Crew[0]), from.ToString());
                Inputs[0] = default; Step(Dt, Moving);
                Assert.IsTrue(Finder.TryFindStationPath(Crew, 8, 0, from, Moving, true, _path), from + " down");
                Assert.IsTrue(Follow(0, _path, Moving), from + " down: stuck");
                Assert.IsTrue(World.CanUseStation(Crew[0], from), from + " back");
            }
        }

        [Test] public void Climbing_Down_Onto_Somebody_Lands_Beside_Them_Or_Is_Refused()
        {
            Put(0, L.hatch.x, L.hatch.z, CrewLevel.Roof); PutAtStation(1, StationId.RoofOperator);
            Inputs[0].Climb = true; Step(Dt, Moving);
            Assert.AreEqual(CrewLevel.Cabin, Crew[0].Level, "lands beside");
            AssertNoOverlap(Moving, "landing");

            Inputs[0] = default; Step(Dt, Moving);
            Put(0, L.hatch.x, L.hatch.z, CrewLevel.Roof);
            Put(1, 0.5f, -0.7f); Put(2, -0.1f, -0.7f); Put(3, 0.3f, -1.3f); Put(4, 0.3f, -0.1f);
            AssertNoOverlap(Moving, "crowd under the hatch");
            Inputs[0].Climb = true; Step(Dt, Moving);
            Assert.AreEqual(CrewLevel.Roof, Crew[0].Level);
            Assert.AreNotEqual(CrewEvents.None, Crew[0].Events & CrewEvents.ClimbBlocked);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void The_Bus_Is_Left_Only_Through_An_Open_Door_While_Stopped(int door)
        {
            float z = L.doors[door].z, r = L.crewRadius, inside = L.halfWidth - r;
            var open = CrewDoors.Stopped(door == 0, door == 1);
            var otherOpen = CrewDoors.Stopped(door != 0, door != 1);
            var openButMoving = new CrewDoors { BusStopped = false, OpenMask = 3 };

            foreach (var shut in new[] { CrewDoors.Stopped(), otherOpen, openButMoving })
            {
                Put(0, 0.2f, z); Move(0, 1f, 0f); Run(2f, shut);
                Assert.AreEqual(inside, Crew[0].X, 0.001f, "held inside");
            }

            Put(0, 0.2f, z); Move(0, 1f, 0f); Run(2f, open);
            Assert.IsTrue(World.IsOutside(Crew[0]), "out through the open door");
            Assert.AreEqual(0f, World.FeetY(Crew[0]));
            Assert.AreEqual(L.halfWidth + World.Tuning.WallThickness + World.Tuning.KerbDepth - r, Crew[0].X, 0.001f, "kerb is small");
            // past the door the ground goes on, all the way to the ends of the strip round the bus (DR-0024)
            float stripEnd = L.halfLength + World.Tuning.WallThickness + World.Tuning.KerbDepth - r;
            Move(0, 0f, 1f); Run(10f, open);
            Assert.AreEqual(stripEnd, Crew[0].Z, 0.001f, "front end of the strip");
            Move(0, 0f, -1f); Run(12f, open);
            Assert.AreEqual(-stripEnd, Crew[0].Z, 0.001f, "rear end of the strip");

            Put(0, 1.9f, z); Move(0, -1f, 0f); Run(2f, CrewDoors.Stopped());
            Assert.AreEqual(L.halfWidth + World.Tuning.WallThickness + r, Crew[0].X, 0.001f, "locked out while the door is shut");
            Run(2f, open);
            Assert.IsFalse(World.IsOutside(Crew[0]), "back in the same way");
            Assert.AreEqual(L.floorY, World.FeetY(Crew[0]));
        }

        [Test] public void Beside_The_Door_Gap_The_Wall_Holds()
        {
            Put(0, 0.3f, 0.35f - 0.4f); Move(0, 1f, 0f); Run(2f, CrewDoors.Stopped(true, true));
            Assert.IsFalse(World.IsOutside(Crew[0]));
            AssertNoOverlap(CrewDoors.Stopped(true, true), "beside the gap");
        }

        [Test] public void A_Bus_Moving_Off_Takes_People_Outside_Or_In_The_Doorway_Back_In()
        {
            float z = L.doors[1].z;
            Put(0, 2.0f, z); Put(1, L.halfWidth + 0.04f, L.doors[0].z);
            Step(Dt, CrewDoors.Stopped(true, true));
            AssertAt(0, 2.0f, z, 0f, "outside is fine while stopped");
            Step(Dt, Moving);
            for (int i = 0; i < 2; i++)
            {
                Assert.AreNotEqual(CrewEvents.None, Crew[i].Events & CrewEvents.Recovered);
                Assert.LessOrEqual(Crew[i].X, L.halfWidth - L.crewRadius + 0.001f);
            }
            AssertAt(0, L.halfWidth - L.crewRadius, z, 0.001f, "just inside the same door");
            AssertNoOverlap(Moving, "after driving off");
        }

        [Test] public void A_Door_Closing_On_Somebody_Pushes_Them_To_Their_Side()
        {
            float z = L.doors[1].z, t = World.Tuning.WallThickness;
            Put(0, L.halfWidth - 0.1f, z); Put(1, L.halfWidth + t + 0.1f, L.doors[0].z);
            Step(Dt, CrewDoors.Stopped());
            AssertAt(0, L.halfWidth - L.crewRadius, z, 0.001f, "inside half");
            AssertAt(1, L.halfWidth + t + L.crewRadius, L.doors[0].z, 0.001f, "outside half");
        }
    }
}
