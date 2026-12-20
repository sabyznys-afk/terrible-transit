using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Crew.Tests
{
    /// <summary>The minibus layout walked by the same simulation as the city bus: every station, the roof, the doors and the shape of the body.</summary>
    public class MinibusCrewTests : CrewTestBase
    {
        static readonly CrewDoors Moving = CrewDoors.Moving;
        readonly List<CrewWaypoint> _path = new List<CrewWaypoint>();

        static string Text(string name)
        {
            foreach (var root in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                var path = Path.Combine(root, "Assets/Layout/" + name);
                if (File.Exists(path)) return File.ReadAllText(path);
            }
            Assert.Fail("layout file not found: " + name);
            return null;
        }

        [SetUp]
        public void UseTheMinibus()          // runs after the base set-up, which loads the city bus
        {
            L = CrewLayoutJson.Parse(Text("minibus_layout.json"));
            Use(new CrewWorld(L));
        }

        [Test] public void It_Is_Clearly_Shorter_And_Narrower_Than_The_City_Bus()
        {
            var city = CrewLayoutJson.Parse(Text("city_bus_layout.json"));
            Assert.Less(L.halfLength, 0.6f * city.halfLength);
            Assert.Less(L.halfWidth, city.halfWidth);
            Assert.Less(L.seats.Length, city.seats.Length / 2);
        }

        [Test] public void Everything_Is_Inside_The_Body()
        {
            foreach (var s in L.stations)
            {
                Assert.LessOrEqual(Math.Abs(s.x) + L.crewRadius, L.halfWidth, s.id);
                Assert.LessOrEqual(Math.Abs(s.z) + L.crewRadius, L.halfLength, s.id);
            }
            foreach (var s in L.solids)
            {
                Assert.LessOrEqual(Math.Abs(s.x) + s.w / 2f, L.halfWidth + 0.001f, s.id);
                Assert.LessOrEqual(Math.Abs(s.z) + s.l / 2f, L.halfLength + 0.001f, s.id);
            }
            foreach (var p in L.seats)
            {
                Assert.LessOrEqual(Math.Abs(p.x) + L.seatWidth / 2f, L.halfWidth + 0.001f, "seat at z " + p.z);
                Assert.LessOrEqual(Math.Abs(p.z) + L.seatLength / 2f, L.halfLength + 0.001f, "seat at z " + p.z);
            }
            foreach (var d in L.doors) Assert.LessOrEqual(Math.Abs(d.z) + d.width / 2f, L.halfLength - 0.2f, d.id);
        }

        [Test] public void Seats_Stay_Clear_Of_Each_Other_The_Doorways_The_Ladder_And_The_Crew()
        {
            for (int i = 0; i < L.seats.Length; i++)
            {
                var a = L.seats[i];
                for (int j = i + 1; j < L.seats.Length; j++)
                    Assert.IsTrue(Math.Abs(a.x - L.seats[j].x) >= L.seatWidth || Math.Abs(a.z - L.seats[j].z) >= L.seatLength - 0.001f, "seats " + i + " and " + j);
                if (a.x > 0f)
                    foreach (var d in L.doors) Assert.GreaterOrEqual(Math.Abs(a.z - d.z), (d.width + L.seatLength) / 2f, "seat " + i + " in the " + d.id + " doorway");
                foreach (var s in L.solids)
                    if (s.id == "roof_ladder" || s.id.EndsWith("console") || s.id == "supervisor_desk" || s.id == "door_pedestal")
                        Assert.IsTrue(Math.Abs(a.x - s.x) >= (L.seatWidth + s.w) / 2f || Math.Abs(a.z - s.z) >= (L.seatLength + s.l) / 2f, "seat " + i + " in " + s.id);
                foreach (var s in L.stations)
                {
                    float dx = Math.Max(0f, Math.Abs(s.x - a.x) - L.seatWidth / 2f), dz = Math.Max(0f, Math.Abs(s.z - a.z) - L.seatLength / 2f);
                    Assert.GreaterOrEqual(dx * dx + dz * dz, L.crewRadius * L.crewRadius - 0.0001f, "seat " + i + " in " + s.id);
                }
            }
        }

        [Test] public void Each_Stand_Point_Is_Free_And_Usable_Only_There()
        {
            foreach (var id in AllStations)
            {
                PutAtStation(0, id);
                Assert.IsNull(Violation(Crew, 0, Moving), id + " stand point");
                Assert.IsTrue(World.IsWalkable(Crew[0].Level, Crew[0].X, Crew[0].Z, Moving), id.ToString());
                foreach (var other in AllStations) Assert.AreEqual(other == id, World.CanUseStation(Crew[0], other), "at " + id + " using " + other);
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

        [Test] public void Each_Station_Is_Reachable_From_Both_Doors_While_The_Other_Seven_Stand()
        {
            var doors = CrewDoors.Stopped(true, true);
            var failed = new List<string>();
            foreach (var door in L.doors)
                foreach (var to in AllStations)
                {
                    Crew = new CrewState[8];
                    int slot = 1;
                    foreach (var other in AllStations) if (other != to) PutAtStation(slot++, other);
                    Put(0, L.halfWidth + 0.8f, door.z);
                    Assert.IsTrue(World.IsOutside(Crew[0]));
                    if (!Finder.TryFindStationPath(Crew, 8, 0, to, doors, true, _path) || !Follow(0, _path, doors) || !World.CanUseStation(Crew[0], to))
                        failed.Add(door.id + " to " + to);
                }
            CollectionAssert.IsEmpty(failed);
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
    }
}
