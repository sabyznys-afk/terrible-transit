using System;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Crew;
using TerribleTransit.Crew.Tests;
using TerribleTransit.Fleet;
using TerribleTransit.Game;

public sealed class HopperCrewTests : OwnBodyCrewTests
{
    protected override string LayoutFile => FleetCatalog.Hopper.LayoutFile;

    [Test] public void It_Is_Narrower_Than_Every_Other_Bus_Of_The_Game()
    {
        foreach (var other in new[] { "city_bus", "minibus", "regional_coach", "highway_coach", "party_bus" })
            Assert.Less(L.halfWidth, Layout(other + "_layout.json").halfWidth - 0.05f, other);
    }
}

public sealed class HeritageCrewTests : OwnBodyCrewTests
{
    protected override string LayoutFile => FleetCatalog.Heritage.LayoutFile;

    [Test] public void It_Has_A_High_Floor_With_Steps_And_Narrow_Doors()
    {
        Assert.AreEqual(3, L.stepWell.risers);
        Assert.Greater(L.floorY, Layout("city_bus_layout.json").floorY + 0.3f);
        foreach (var d in L.doors) Assert.Less(d.width, 1f, d.id);
    }
}

public sealed class ArticulatedCrewTests : OwnBodyCrewTests
{
    protected override string LayoutFile => FleetCatalog.Articulated.LayoutFile;

    [Test] public void Nothing_Is_Fixed_Across_The_Joint()
    {
        float hitch = -FleetCatalog.Articulated.Joint.HitchBehindM, z0 = hitch - 0.7f, z1 = hitch + 0.7f;
        foreach (var p in L.seats) Assert.IsTrue(p.z + L.seatLength / 2f <= z0 + 0.001f || p.z - L.seatLength / 2f >= z1 - 0.001f, "seat at " + p.z);
        foreach (var s in L.solids) Assert.IsTrue(s.z + s.l / 2f <= z0 || s.z - s.l / 2f >= z1, s.id);
        foreach (var r in L.rails) Assert.IsTrue(r.z1 <= z0 + 0.001f || r.z0 >= z1 - 0.001f, "rail across the joint");
        Assert.Greater(L.roofWalk.z0, z1, "the walkable roof is the front section's");
        Assert.AreEqual(3, L.doors.Length);
    }
}

/// <summary>The specs say what the layout files hold.</summary>
public sealed class FleetLayoutTests
{
    static readonly string[] Ids = FleetCatalog.All.Select(s => s.Id).ToArray();

    static BusData Load(VehicleSpec s) => new BusData(LayoutFiles.Read(s.LayoutFile));

    [TestCaseSource(nameof(Ids))]
    public void SpecMatchesItsLayout(string id)
    {
        var s = FleetCatalog.ById(id); var d = Load(s);
        Assert.AreEqual(s.HalfLength, d.Layout.halfLength, 0.006f);
        Assert.AreEqual(s.HalfWidth, d.Layout.halfWidth, 0.006f);
        Assert.AreEqual(s.LengthM, d.Number("bodyLength"), 0.001f);
        Assert.AreEqual(s.WidthM, d.Number("bodyWidth"), 0.001f);
        Assert.AreEqual(s.HeightM, d.Number("bodyHeight"), 0.001f);
        Assert.AreEqual(s.Seats, d.Layout.seats.Length);
        Assert.AreEqual(s.Standing, d.Count("standing"));
        Assert.AreEqual(s.Doors, d.Layout.doors.Length);
        Assert.AreEqual(8, d.Layout.stations.Length);
        Assert.Greater(s.LengthM, s.Handling.WheelbaseM + 3.5f, "overhangs beyond the axles");
        Assert.Less(Math.Abs(s.FrontAxleZ), s.HalfLength); Assert.Less(Math.Abs(s.RearAxleZ), s.HalfLength);
        if (s.Joint == null) Assert.AreEqual(s.Handling.WheelbaseM, s.FrontAxleZ - s.RearAxleZ, 0.001f);
        else Assert.AreEqual(s.Joint.HitchToAxleM, -s.Joint.HitchBehindM - s.RearAxleZ, 0.001f);
    }

    [TestCaseSource(nameof(Ids))]
    public void SeatsAndStandingPlacesAreClear(string id)
    {
        var s = FleetCatalog.ById(id); var d = Load(s); var l = d.Layout;
        foreach (var p in l.seats)
            foreach (var part in l.solids.Where(x => !x.id.StartsWith("wheelbox") && x.id != "conductor_counter"))
                Assert.IsFalse(Math.Abs(p.x - part.x) < (l.seatWidth + part.w) / 2f - 0.001f && Math.Abs(p.z - part.z) < (l.seatLength + part.l) / 2f - 0.001f, $"seat {p.x},{p.z} in {part.id}");
        const float r = 0.22f;
        var spots = d.Spots("standing");
        for (int i = 0; i < spots.Length; i++)
        {
            var a = spots[i];
            Assert.LessOrEqual(Math.Abs(a.x) + r, l.halfWidth, "spot " + i);
            Assert.LessOrEqual(Math.Abs(a.z) + r, l.halfLength, "spot " + i);
            for (int j = i + 1; j < spots.Length; j++) Assert.GreaterOrEqual(Length(a.x - spots[j].x, a.z - spots[j].z), 2f * r - 0.001f, $"spots {i} and {j}");
            foreach (var at in l.stations) Assert.GreaterOrEqual(Length(a.x - at.x, a.z - at.z), r + l.crewRadius, $"spot {i} on {at.id}");
            foreach (var part in l.solids) Assert.GreaterOrEqual(Length(Math.Max(0f, Math.Abs(a.x - part.x) - part.w / 2f), Math.Max(0f, Math.Abs(a.z - part.z) - part.l / 2f)), r - 0.001f, $"spot {i} in {part.id}");
            foreach (var p in l.seats) Assert.GreaterOrEqual(Length(Math.Max(0f, Math.Abs(a.x - p.x) - l.seatWidth / 2f), Math.Max(0f, Math.Abs(a.z - p.z) - l.seatLength / 2f)), r - 0.001f, $"spot {i} in a seat");
            foreach (var door in l.doors) Assert.IsFalse(a.x > 0.4f && Math.Abs(a.z - door.z) < door.width / 2f + r, $"spot {i} in the {door.id} doorway");
        }
    }

    [TestCaseSource(nameof(Ids))]
    public void ThereIsALuggageBayAWalkerCanReach(string id)
    {
        var world = new CrewWorld(Load(FleetCatalog.ById(id)).Layout);
        var bags = new LooseBags(world);
        float z = bags.BayBackZ + 0.1f;
        bool floor = false;
        for (float x = -world.Layout.halfWidth; x <= world.Layout.halfWidth; x += 0.02f) floor |= world.IsWalkable(CrewLevel.Cabin, x, z, CrewDoors.Moving);
        Assert.IsTrue(floor, "no floor in the bay at z " + z);
        Assert.Less(bags.BayBackZ, -world.Layout.halfLength / 2f, "the bay is at the back");
    }

    static float Length(float x, float z) => (float)Math.Sqrt(x * x + z * z);
}
