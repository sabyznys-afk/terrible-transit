using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Sim;

public sealed class SweptPathTests
{
    static List<P2> Straight() => new List<P2> { new P2(0, 0), new P2(0, 80) };

    [Test]
    public void PassingNeedsBodyLaneAndBuildingsForEveryBus()
    {
        foreach (var bus in SweptBus.All)
        {
            // a lane 1.75 m right of the middle of a wide straight street
            Func<P2, double> wide = p => 6 - Math.Abs(p.X + 1.75);
            Assert.IsTrue(SweptPath.Analyse(Straight(), bus, wide, 1.75).Passes, bus.Id);
            Assert.IsFalse(SweptPath.Analyse(Straight(), bus, p => 1.2 - Math.Abs(p.X), 1.75).Passes, bus.Id + " body over the kerb");
            Assert.IsFalse(SweptPath.Analyse(Straight(), bus, wide, 0.5).Passes, bus.Id + " into the other lane");
            Assert.IsFalse(SweptPath.Analyse(Straight(), bus, wide, 1.75, p => p.X > 1 && p.Z > 40).Passes, bus.Id + " into a building");
        }
    }

    // a right turn from +z into +x with its lane line rounded at the given radius; the lane lines meet at the origin
    static List<P2> RightTurn(double radius)
    {
        var line = new List<P2> { new P2(0, -60) };
        for (int a = 0; a <= 90; a += 2)
        {
            double r = a * Math.PI / 180;
            line.Add(new P2(radius - radius * Math.Cos(r), -radius + radius * Math.Sin(r)));
        }
        line.Add(new P2(60, 0));
        return line;
    }

    // two streets crossing, each 1.75 m left of its lane line above
    static Func<P2, double> Crossing(double width) => SweptPathRoads.Kerbs(new (IReadOnlyList<P2>, double)[]
    {
        (new List<P2> { new P2(-1.75, -80), new P2(-1.75, 80) }, width),
        (new List<P2> { new P2(-80, 1.75), new P2(80, 1.75) }, width)
    });

    [Test]
    public void OnAStraightTheBusSweepsItsOwnWidth()
    {
        foreach (var bus in SweptBus.All)
        {
            var r = SweptPath.Analyse(Straight(), bus);
            Assert.That(r.OffTrackingM, Is.LessThan(0.001), bus.Id);
            Assert.That(r.SteerDeg, Is.LessThan(0.01), bus.Id);
            Assert.That(r.SweptWidthM, Is.EqualTo(bus.WidthM).Within(0.001), bus.Id);
            Assert.IsTrue(r.KeepsToItsLane, bus.Id);
        }
    }

    [Test]
    public void OnACircleTheRearAxleSettlesInside()
    {
        const double R = 15;
        var line = new List<P2>();
        for (int a = 0; a <= 270; a += 2) line.Add(new P2(R - R * Math.Cos(a * Math.PI / 180), R * Math.Sin(a * Math.PI / 180)));
        var bus = SweptBus.City;
        var r = SweptPath.Analyse(line, bus);
        Assert.That(r.OffTrackingM, Is.EqualTo(R - Math.Sqrt(R * R - bus.WheelbaseM * bus.WheelbaseM)).Within(0.1));
        Assert.That(r.SteerDeg, Is.EqualTo(Math.Asin(bus.WheelbaseM / R) * 180 / Math.PI).Within(1.5));
        Assert.That(r.SweptWidthM, Is.GreaterThan(bus.WidthM + 1.5));
    }

    [Test]
    public void AShorterBusCutsInLess()
    {
        var mini = SweptPath.Analyse(RightTurn(15), SweptBus.Minibus);
        var city = SweptPath.Analyse(RightTurn(15), SweptBus.City);
        Assert.That(mini.OffTrackingM, Is.LessThan(city.OffTrackingM));
        Assert.That(mini.SweptWidthM, Is.LessThan(city.SweptWidthM));
    }

    [Test]
    public void ARightTurnBetweenNarrowStreetsPutsWheelsOverTheKerb()
    {
        Assert.IsFalse(SweptPath.Analyse(RightTurn(15), SweptBus.City, Crossing(7.6)).WheelsStayOnRoad);
        Assert.IsTrue(SweptPath.Analyse(RightTurn(15), SweptBus.City, Crossing(24)).WheelsStayOnRoad);
    }

    [Test]
    public void TheSweptBoxesReachAPostInsideTheTurn()
    {
        // a post just inside the turn
        var post = new P2(5.8, -5.8);
        Func<P2, double, double, double, bool> free = (c, halfWidth, halfLength, yaw) =>
        {
            var d = post - c;
            var forward = new P2(Math.Sin(yaw), Math.Cos(yaw));
            return Math.Abs(P2.Dot(d, forward)) > halfLength || Math.Abs(P2.Dot(d, forward.Right)) > halfWidth;
        };
        Assert.IsFalse(SweptPath.PathFree(SweptBus.City, free)(RightTurn(15)));
        Assert.IsTrue(SweptPath.PathFree(SweptBus.City, free)(Straight()));
    }

    [Test]
    public void TheSizesAgreeWithTheHandlingProfiles()
    {
        var pairs = new[]
        {
            (SweptBus.Minibus, HandlingProfiles.Minibus, 8.2), (SweptBus.City, HandlingProfiles.City, 14.5),
            (SweptBus.Regional, HandlingProfiles.Regional, 11.0), (SweptBus.Highway, HandlingProfiles.Highway, 13.0),
            (SweptBus.Party, HandlingProfiles.Party, 11.5)
        };
        foreach (var (bus, profile, length) in pairs)
        {
            Assert.That(bus.WheelbaseM, Is.EqualTo(profile.WheelbaseM).Within(0.001), bus.Id);
            Assert.That(bus.MaxSteerDeg, Is.EqualTo(profile.MaxSteerDeg).Within(0.001), bus.Id);
            Assert.That(bus.LengthM, Is.EqualTo(length).Within(0.001), bus.Id);
        }
    }

    /// <summary>A report, not a bar: how the city bus sweeps the corners the planner takes today.</summary>
    [Test]
    public void TheCitysCornersAreReported()
    {
        var planner = City.Shared.Planner;
        var turns = SweptPathRoads.Turns(planner, SweptBus.City);
        Assert.Greater(turns.Count, 0);
        TestContext.Progress.WriteLine($"swept path, city bus: {turns.Count} corners; steers {turns.Count(t => t.Report.Steers)}, " +
            $"wheels on the road {turns.Count(t => t.Report.WheelsStayOnRoad)}, keeps to its lane {turns.Count(t => t.Report.KeepsToItsLane)}");
        TestContext.Progress.WriteLine("worst: " + turns.OrderBy(t => t.Report.WheelKerbM).First().Report);
    }
}
