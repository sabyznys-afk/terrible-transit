using NUnit.Framework;
using TerribleTransit.Game;

/// <summary>The driving of -ttSmoke (DR-0014) against the generated city of each route: off the road, into something, out again.</summary>
public class SmokeDriverTests
{
    [TestCase("Stage3/RouteE_Quarry")]          // level 15 starts here
    [TestCase("Stage1/RouteA_DowntownLoop")]
    public void The_Smoke_Drive_Leaves_The_Road_Hits_Something_Backs_Out_And_Returns(string folder)
    {
        var bus = FreeRoamCityTests.Bus(folder, out var world, out _);
        bus.AutoSteer = false; bus.AssistLevel = 0.5f;
        for (int i = 0; i < 1800 && bus.OdometerM < 20f; i++) { bus.TargetSpeedMps = 8f; bus.Step(); }
        Assert.GreaterOrEqual(bus.OdometerM, 20f, "forward");

        bool hit = false, off = false;
        foreach (var target in SmokeDriver.Targets(world, bus.Position.X, bus.Position.Z, bus.YawDegrees * 0.0174533f, 6))
        {
            off = false;
            int returns = bus.Returns;
            for (int i = 0; i < 60 * 35 && !hit && bus.Returns == returns; i++)
            {
                bus.SteerCommand = SmokeDriver.Steer(bus.Position.X, bus.Position.Z, bus.YawDegrees * 0.0174533f, target.X, target.Z);
                bus.TargetSpeedMps = bus.SpeedKph < 22f ? 6f : 0f;
                bus.Step();
                off |= bus.OffRoadM > 10f;
                hit = off && bus.EdgeContact;
            }
            if (hit) break;
            bus.BackToRoad();
        }
        Assert.IsTrue(off, "off the road"); Assert.IsTrue(hit, "nothing stopped it");
        Assert.IsTrue(world.Free(bus.Box));

        float from = bus.OdometerM; var spot = bus.Position;
        bus.SteerCommand = 0f; bus.TargetSpeedMps = 0f; bus.ReverseInput = 1f;
        for (int i = 0; i < 60 * 20 && bus.OdometerM - from < 3f; i++) bus.Step();
        Assert.Greater(System.Math.Abs(bus.Position.X - spot.X) + System.Math.Abs(bus.Position.Z - spot.Z), 1f, "backed out");
        Assert.IsTrue(world.Free(bus.Box));

        bus.ReverseInput = 0f; bus.BackToRoad();
        Assert.Less(bus.OffRoadM, 2f);
    }
}
