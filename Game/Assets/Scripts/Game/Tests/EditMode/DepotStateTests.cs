using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;

using TerribleTransit.Sim;

namespace TerribleTransit.Game.EditModeTests
{
    /// <summary>The depot's choice model, its wire format and its yard: pure C#, no scene.</summary>
    public class DepotStateTests
    {
        const ulong Host = 1, Mate = 2, Third = 3;
        static readonly int[] Stops = { 1, 2, 1, 1, 2, 1, 1, 2, 1, 1, 2, 1 };       // the 12 chunks of the downtown route (16 stops)

        static DepotState Make() => new DepotState(DepotCatalog.Buses, DepotCatalog.Routes(Stops));

        [Test] public void Catalog_Offers_Every_Bus_With_Its_Own_Body_And_No_Placeholders()
        {
            var buses = DepotCatalog.Buses;
            Assert.AreEqual(BusType.CityBus, buses[0].Type); Assert.IsFalse(buses[0].Placeholder, "the city bus is the real one");
            Assert.AreEqual(BusType.Minibus, buses[1].Type); Assert.IsFalse(buses[1].Placeholder, "the minibus has its own body");
            Assert.AreEqual(BusType.PartyBus, buses[2].Type); Assert.IsFalse(buses[2].Placeholder, "the party bus has its own body");
            Assert.AreEqual(BusType.RegionalCoach, buses[3].Type); Assert.AreEqual(BusType.HighwayCoach, buses[4].Type);
            Assert.IsFalse(buses[3].Placeholder || buses[4].Placeholder, "the coaches have their own bodies");
            Assert.AreEqual(5, buses.Count);
            Assert.AreEqual(buses.Count, buses.Select(b => b.Type).Distinct().Count());
        }

        [Test] public void Routes_Are_Measured_From_The_Chunks()
        {
            var routes = DepotCatalog.Routes(Stops);
            Assert.AreEqual(3, routes.Count);
            Assert.AreEqual(16, routes[0].Stops); Assert.AreEqual(1800f, routes[0].LengthM);
            Assert.AreEqual(900f, routes[1].LengthM); Assert.AreEqual(1 + 2 + 1 + 1 + 2 + 1, routes[1].Stops);
            Assert.AreEqual(1800f, routes[2].LengthM); Assert.AreEqual(8, routes[2].Stops, "an express serves every second of 16 stops");
        }

        [Test] public void Serve_Keeps_Every_Nth_Stop_Across_Chunks()
        {
            var express = DepotCatalog.Routes(Stops)[2]; int passed = 0;
            var all = new List<float>();
            foreach (var n in Stops) all.AddRange(express.Serve(new float[n].Select((_, i) => 0.1f * (i + 1)).ToArray(), ref passed));
            Assert.AreEqual(8, all.Count); Assert.AreEqual(16, passed);
        }

        [Test] public void The_Dispatcher_Waits_For_The_Bus_To_Be_Prepared()
        {
            var s = Make(); s.NeedsPreparation = true; s.Add(Host, true); s.Add(Mate, false); s.SetReady(Mate, true);
            Assert.AreEqual(StartCheck.NotPrepared, s.Check);
            Assert.IsTrue(s.Prepare(Mate, DepotTask.Fuel), "anybody in the depot can lend a hand");
            Assert.IsTrue(s.Prepare(Host, DepotTask.Supplies));
            Assert.AreEqual(StartCheck.NotPrepared, s.Check, "the battery is still flat");
            Assert.IsTrue(s.Prepare(Host, DepotTask.Battery));
            Assert.AreEqual(StartCheck.Ok, s.Check); Assert.AreEqual(DepotTask.All, s.Prepared);
            Assert.IsFalse(s.Prepare(Third, DepotTask.Fuel), "a stranger");
            Assert.IsFalse(s.Prepare(Host, DepotTask.All), "one job at a time");
            Assert.IsFalse(s.Prepare(Host, (DepotTask)8), "no such job");
        }

        [Test] public void Another_Bus_Has_To_Be_Prepared_Afresh()
        {
            var s = Make(); s.NeedsPreparation = true; s.Add(Host, true);
            s.Prepare(Host, DepotTask.Fuel); s.SelectRoute(Host, 1);
            Assert.AreEqual(DepotTask.Fuel, s.Prepared, "the line has nothing to do with the tank");
            s.SelectBus(Host, 1);
            Assert.AreEqual(DepotTask.None, s.Prepared);
        }

        [Test] public void Preparation_Arrives_Over_The_Wire()
        {
            var host = Make(); host.NeedsPreparation = true; host.Add(Host, true); host.Add(Mate, false); host.Prepare(Mate, DepotTask.Battery);
            var client = Make(); client.NeedsPreparation = true;
            Assert.IsTrue(client.Decode(host.Encode())); Assert.AreEqual(DepotTask.Battery, client.Prepared);
            var bad = host.Encode(); bad[bad.Length - 1] = 8;
            Assert.IsFalse(client.Decode(bad), "a job that does not exist"); Assert.AreEqual(DepotTask.Battery, client.Prepared);
        }

        [Test] public void Only_The_Host_Chooses()
        {
            var s = Make(); s.Add(Host, true); s.Add(Mate, false);
            Assert.IsFalse(s.SelectRoute(Mate, 1)); Assert.IsFalse(s.SelectBus(Mate, 1)); Assert.AreEqual(0, s.Route); Assert.AreEqual(0, s.Bus);
            Assert.IsTrue(s.SelectRoute(Host, 2)); Assert.IsTrue(s.SelectBus(Host, 1));
            Assert.AreEqual(2, s.Route); Assert.AreEqual(1, s.Bus); Assert.AreEqual(BusType.Minibus, s.ToShift().Bus); Assert.AreEqual(2, s.ToShift().RouteIndex);
        }

        [Test] public void A_Choice_That_Does_Not_Exist_Is_Refused()
        {
            var s = Make(); s.Add(Host, true);
            Assert.IsFalse(s.SelectRoute(Host, 3)); Assert.IsFalse(s.SelectRoute(Host, -1)); Assert.IsFalse(s.SelectBus(Host, 99));
            Assert.IsFalse(s.SelectRoute(Third, 1), "a stranger is not the host");
        }

        [Test] public void Alone_The_Ready_Check_Is_Trivial()
        {
            var s = Make(); Assert.AreEqual(StartCheck.NoHost, s.Check, "nobody here, nothing to start");
            s.Add(Host, true); Assert.IsTrue(s.CanStart);
        }

        [Test] public void Start_Waits_For_Every_Other_Player()
        {
            var s = Make(); s.Add(Host, true); s.Add(Mate, false); s.Add(Third, false);
            Assert.AreEqual(StartCheck.NotReady, s.Check);
            s.SetReady(Mate, true); Assert.IsFalse(s.CanStart);
            s.SetReady(Third, true); Assert.IsTrue(s.CanStart); Assert.AreEqual(3, s.ReadyCount);
            s.SetReady(Mate, false); Assert.IsFalse(s.CanStart);
        }

        [Test] public void Somebody_Leaving_Does_Not_Block_The_Others()
        {
            var s = Make(); s.Add(Host, true); s.Add(Mate, false); s.Add(Third, false); s.SetReady(Mate, true);
            Assert.IsFalse(s.CanStart); s.Remove(Third); Assert.IsTrue(s.CanStart);
        }

        [Test] public void Changing_The_Choice_Takes_Everybodys_Ready_Back()
        {
            var s = Make(); s.Add(Host, true); s.Add(Mate, false); s.SetReady(Mate, true); Assert.IsTrue(s.CanStart);
            s.SelectRoute(Host, 1); Assert.IsFalse(s.IsReady(Mate), "they said ready to another line"); Assert.IsFalse(s.CanStart);
            s.SetReady(Mate, true); s.SelectRoute(Host, 1); Assert.IsTrue(s.CanStart, "choosing what is already chosen changes nothing");
        }

        [Test] public void The_Host_Leaving_Leaves_Nobody_To_Start()
        {
            var s = Make(); s.Add(Host, true); s.Add(Mate, false); s.SetReady(Mate, true);
            s.Remove(Host); Assert.AreEqual(StartCheck.NoHost, s.Check); Assert.IsFalse(s.CanStart);
        }

        [Test] public void Every_Bus_Has_Its_Own_Bay_And_Nothing_Overlaps()
        {
            var buses = DepotCatalog.Buses;
            Assert.GreaterOrEqual(DepotHall.BayX.Length, buses.Count, "a bay for every bus");
            var north = DepotHall.MinZ + DepotHall.Depth;
            for (int b = 0; b < buses.Count; b++)
            {
                Assert.AreEqual(b, DepotHall.BusInBay(b, buses.Count));
                var at = DepotHall.BayBus(b, buses[b]);
                Assert.Less(at.z + at.length * 0.5f, north, buses[b].Id + " is inside the hall");
                Assert.Greater(at.z - at.length * 0.5f, DepotHall.MinZ + 10f, buses[b].Id + " leaves the walkway free");
                Assert.Less(Math.Abs(at.x - DepotHall.CentreX) + DepotHall.BusWidth * 0.5f, DepotHall.Width * 0.5f);
                if (b > 0) Assert.Greater(at.x - DepotHall.BayBus(b - 1, buses[b - 1]).x, DepotHall.BusWidth + 2f, "room to walk between " + buses[b - 1].Id + " and " + buses[b].Id);
            }
        }

        [Test] public void Each_Own_Body_Fits_Its_Handling_Wheelbase_And_Its_Bay()
        {
            var files = new[] { (BusType.CityBus, "city_bus"), (BusType.Minibus, "minibus"), (BusType.RegionalCoach, "regional_coach"), (BusType.HighwayCoach, "highway_coach"), (BusType.PartyBus, "party_bus") };
            foreach (var (type, name) in files)
            {
                var layout = BusLayout.Parse(System.IO.File.ReadAllText("Assets/Layout/" + name + "_layout.json"));
                Assert.Greater(2f * layout.halfLength, HandlingProfiles.For(type).WheelbaseM + 3.5f, name + ": overhangs beyond the axles");
                Assert.AreEqual(8, layout.stations.Length, name);
                if (type != BusType.CityBus) Assert.AreEqual(2f * layout.halfLength + 0.28f, DepotCatalog.Buses[DepotCatalog.BusIndexOf(type)].BodyScaleZ * DepotHall.BusLength, 0.01f, name + ": its footprint in the bay");
            }
        }

        [Test] public void The_Party_Bus_Is_Mostly_Standing_Room_On_A_Dance_Floor()
        {
            var party = BusLayout.Parse(System.IO.File.ReadAllText("Assets/Layout/party_bus_layout.json"));
            Assert.Greater(party.standing.Length, party.seats.Length * 3 / 2, "more dancers than seats");
            float r = party.passengerRadius;
            for (int i = 0; i < party.standing.Length; i++)
            {
                var a = party.standing[i];
                Assert.LessOrEqual(Math.Abs(a.x) + r, party.halfWidth, "spot " + i);
                Assert.LessOrEqual(Math.Abs(a.z) + r, party.halfLength, "spot " + i);
                for (int j = i + 1; j < party.standing.Length; j++)
                    Assert.GreaterOrEqual(Distance(a.x - party.standing[j].x, a.z - party.standing[j].z), 2f * r, "spots " + i + " and " + j);
                foreach (var s in party.stations) Assert.GreaterOrEqual(Distance(a.x - s.x, a.z - s.z), r + party.crewRadius, "spot " + i + " on " + s.id);
                foreach (var s in party.solids)
                    Assert.GreaterOrEqual(Distance(Math.Max(0f, Math.Abs(a.x - s.x) - s.w / 2f), Math.Max(0f, Math.Abs(a.z - s.z) - s.l / 2f)), r - 0.001f, "spot " + i + " in " + s.id);
                foreach (var p in party.seats)
                    Assert.GreaterOrEqual(Distance(Math.Max(0f, Math.Abs(a.x - p.x) - party.seatWidth / 2f), Math.Max(0f, Math.Abs(a.z - p.z) - party.seatLength / 2f)), r - 0.001f, "spot " + i + " in a seat");
                foreach (var d in party.doors) Assert.IsFalse(a.x > 0.4f && Math.Abs(a.z - d.z) < d.width / 2f + r, "spot " + i + " in the " + d.id + " doorway");
            }
        }

        static float Distance(float x, float z) => (float)Math.Sqrt(x * x + z * z);

        [Test] public void Players_Are_Unique_And_Limited_To_Eight()
        {
            var s = Make(); Assert.IsTrue(s.Add(Host, true)); Assert.IsFalse(s.Add(Host, false)); Assert.IsFalse(s.Add(0, false));
            for (ulong i = 2; i <= 8; i++) Assert.IsTrue(s.Add(i, false));
            Assert.IsFalse(s.Add(9, false)); Assert.AreEqual(8, s.Count);
        }

        [Test] public void Snapshot_Reaches_A_Client_Unchanged()
        {
            var host = Make(); host.Add(Host, true); host.Add(Mate, false); host.Add(Third, false);
            host.SelectBus(Host, 2); host.SelectRoute(Host, 1); host.SetReady(Mate, true);
            var bytes = host.Encode();
            Assert.AreNotEqual(64, bytes.Length, "the lobby's station table is 64 bytes and must not mistake this for it");
            var client = Make();
            Assert.IsTrue(client.Decode(bytes));
            Assert.AreEqual(2, client.Bus); Assert.AreEqual(1, client.Route); Assert.AreEqual(Host, client.Host);
            Assert.IsTrue(client.IsReady(Mate)); Assert.IsFalse(client.IsReady(Third)); Assert.AreEqual(host.CanStart, client.CanStart);
            int v = client.Version; Assert.IsTrue(client.Decode(bytes)); Assert.AreEqual(v, client.Version, "the same snapshot again is not a change");
        }

        [Test] public void Snapshot_Never_Has_The_Length_Of_The_Lobby_Table()
        {
            for (int n = 0; n <= DepotState.MaxPlayers; n++)
            {
                var s = Make(); for (ulong i = 1; i <= (ulong)n; i++) s.Add(i, i == 1);
                Assert.AreNotEqual(64, s.Encode().Length, n + " players");
            }
        }

        [Test] public void Hostile_Snapshots_Change_Nothing()
        {
            var good = Make(); good.Add(Host, true); good.Add(Mate, false); var bytes = good.Encode();
            var s = Make(); s.Add(Third, true); int v = s.Version;
            var bad = new List<byte[]> { null, new byte[0], new byte[] { 0xD0 }, bytes.Take(bytes.Length - 1).ToArray(), bytes.Concat(new byte[] { 1 }).ToArray() };
            var wrongTag = (byte[])bytes.Clone(); wrongTag[0] = 0x11; bad.Add(wrongTag);
            var outOfRange = (byte[])bytes.Clone(); outOfRange[1] = 77; bad.Add(outOfRange);
            var routeOut = (byte[])bytes.Clone(); routeOut[2] = 9; bad.Add(routeOut);
            var tooMany = (byte[])bytes.Clone(); tooMany[3] = 200; bad.Add(tooMany);
            var twoHosts = Make(); twoHosts.Add(Host, true); twoHosts.Add(Mate, false); var th = twoHosts.Encode(); th[4 + 9 + 8] |= 2; bad.Add(th);
            var dup = (byte[])bytes.Clone(); System.Array.Copy(bytes, 4, dup, 4 + 9, 8); bad.Add(dup);
            var flags = (byte[])bytes.Clone(); flags[4 + 8] = 0xFF; bad.Add(flags);
            foreach (var b in bad) Assert.IsFalse(s.Decode(b));
            Assert.AreEqual(v, s.Version); Assert.IsTrue(s.Has(Third), "a refused snapshot leaves the old state");
        }

        [Test] public void Positions_Round_Trip_And_Reject_Garbage()
        {
            var one = DepotWire.EncodeOne(-100.5f, -70.25f, 90f, true);
            Assert.IsTrue(DepotWire.DecodeOne(one, out var x, out var z, out var yaw, out var moving));
            Assert.AreEqual(-100.5f, x); Assert.AreEqual(-70.25f, z); Assert.AreEqual(90f, yaw); Assert.IsTrue(moving);
            Assert.IsFalse(DepotWire.DecodeOne(DepotWire.EncodeOne(float.NaN, 0, 0, false), out _, out _, out _, out _));
            Assert.IsFalse(DepotWire.DecodeOne(one.Take(5).ToArray(), out _, out _, out _, out _));
            var all = new List<DepotSight> { new DepotSight { Player = 1, X = 1, Z = 2, Yaw = 3, Moving = true }, new DepotSight { Player = 2, X = 4, Z = 5, Yaw = 6 } };
            var read = new List<DepotSight>();
            Assert.IsTrue(DepotWire.DecodeAll(DepotWire.EncodeAll(all), read)); Assert.AreEqual(2, read.Count); Assert.AreEqual(5f, read[1].Z); Assert.IsTrue(read[0].Moving);
            Assert.IsFalse(DepotWire.DecodeAll(new byte[] { 0xD0, 9 }, read)); Assert.AreEqual(2, read.Count, "a refused message leaves the list");
        }

        // ------------------------------------------------------------ the yard
        [Test] public void The_Yard_Has_The_Four_Places_And_Everybody_Can_Reach_Them()
        {
            var w = DepotWorld.Vozovna();
            foreach (DepotSpotKind kind in System.Enum.GetValues(typeof(DepotSpotKind)))
            {
                var s = w.SpotOf(kind);
                Assert.IsTrue(w.IsFree(s.X, s.Z), kind + " can be stood at");
                Assert.IsTrue(w.TryNearest(s.X, s.Z, out var found) && found.Kind == kind);
            }
            for (int i = 0; i < DepotState.MaxPlayers; i++) { var p = w.Spawn(i); Assert.IsTrue(w.IsFree(p.x, p.z), "arrival " + i); }
        }

        [Test] public void Walking_Stops_At_The_Fence_And_Slides_Along_It()
        {
            var w = DepotWorld.Vozovna(); var spawn = w.Spawn(0);
            var b = new DepotBody { X = spawn.x, Z = spawn.z };
            for (int i = 0; i < 600; i++) b = w.Step(b, -1f, 0f, 0.05f);          // west for 30 s
            Assert.IsTrue(w.IsFree(b.X, b.Z)); Assert.Less(b.X, w.CentreX); Assert.GreaterOrEqual(b.X, w.MinX + 1.5f);
            float z = b.Z; b = w.Step(b, -1f, 1f, 0.5f); Assert.Greater(b.Z, z, "the diagonal still moves along the wall");
        }

        [Test] public void Nobody_Walks_Through_The_Bus_In_Its_Bay()
        {
            var w = DepotWorld.Vozovna(); var bay = w.SpotOf(DepotSpotKind.BusBay);
            var b = new DepotBody { X = bay.X, Z = bay.Z };
            for (int i = 0; i < 200; i++) b = w.Step(b, 0f, 1f, 0.05f);          // north, into the bus
            Assert.IsTrue(w.IsFree(b.X, b.Z)); Assert.Less(b.Z, bay.Z + 4f);
        }

        [Test] public void Trimmed_Yards_Keep_People_Inside_The_Outline()
        {
            var w = new DepotWorld(0, 0, 100, 100);
            w.TrimTo(new List<(float, float)> { (0, 0), (100, 0), (100, 60), (0, 60) });
            Assert.IsTrue(w.IsFree(50, 30)); Assert.IsFalse(w.IsFree(50, 80), "outside the trim");
        }

        [Test] public void A_Position_Sent_By_A_Client_Is_Pulled_Back_Into_The_Yard()
        {
            var w = DepotWorld.Vozovna(); var c = w.Clamp(5000f, 5000f); Assert.IsTrue(w.IsFree(c.x, c.z));
            var inside = w.Spawn(2); var same = w.Clamp(inside.x, inside.z); Assert.AreEqual(inside.x, same.x);
        }
    }
}
