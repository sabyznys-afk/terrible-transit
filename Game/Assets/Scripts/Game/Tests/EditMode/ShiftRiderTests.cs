using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Game;
using TerribleTransit.Passengers;
using TerribleTransit.Recovery;

/// <summary>Rider segments in the shift itself (DemoShiftRiders): who waits, the door, journeys, complaints, resume.</summary>
public sealed class ShiftRiderTests
{
    static readonly float[] Stops = { 100f, 400f, 700f, 1000f, 1300f };
    static readonly PlaceKind[] Places = { PlaceKind.Residential, PlaceKind.Business, PlaceKind.University, PlaceKind.Shopping, PlaceKind.CityCentre };

    static DemoShift Shift(bool keepCounts, ulong seed = 7, float hour = 12f)
    {
        var shift = new DemoShift(Stops, seed, false, 4, 8);
        shift.UseRiders(seed, DemandContext.At(hour), Places, keepCounts);
        return shift;
    }

    static List<PassengerAgent> Waiting(DemoShift s) => Enumerable.Range(0, s.StopCount).SelectMany(s.Waiting).ToList();

    [Test]
    public void EveryoneWaitingIsARiderBoundFurtherAlong()
    {
        var shift = Shift(true);
        Assert.IsTrue(shift.HasRiders);
        var people = Waiting(shift);
        Assert.Greater(people.Count, 0);
        Assert.AreEqual(people.Count, people.Select(a => a.Id).Distinct().Count());
        for (int s = 0; s + 1 < shift.StopCount; s++)
            foreach (var a in shift.Waiting(s))
            {
                Assert.IsTrue(RiderBehaviour.TryProfile(a, out _), "rider " + a.Id);
                Assert.Greater(a.Destination, s);
                Assert.Less(a.Destination, shift.StopCount);
            }
        Assert.AreEqual(0, shift.Waiting(shift.StopCount - 1).Count);
        Assert.AreEqual(people.Count, shift.Boardings.CountIn(Berth.Waiting));
        Assert.IsTrue(people.Any(a => a.Id == shift.VipId));
    }

    [Test]
    public void KeptCountsStayAndDemandFollowsTheHour()
    {
        var plain = new DemoShift(Stops, 7, false, 4, 8);
        var kept = Shift(true);
        for (int s = 0; s < Stops.Length; s++) Assert.AreEqual(plain.Waiting(s).Count, kept.Waiting(s).Count, "stop " + s);
        Assert.Greater(Waiting(Shift(false, 7, 8f)).Count, Waiting(Shift(false, 7, 23.5f)).Count, "morning rush against night");
    }

    [Test]
    public void AShiftThatDoesNotAskIsAsItWas()
    {
        var shift = new DemoShift(Stops, 7, false, 4, 8);
        Assert.IsFalse(shift.HasRiders);
        foreach (var a in Waiting(shift)) Assert.IsFalse(RiderBehaviour.TryProfile(a, out _));
    }

    [Test]
    public void RidersBoardKeepTheirDestinationAndGetOffThere()
    {
        var shift = Shift(true);
        for (float t = 0; t < 120f; t += 0.1f) shift.Tick(0.1f, Stops[0], 0f, null);
        var aboard = shift.Sim.Agents.Where(a => a.State != PassengerState.Alighted).ToList();
        Assert.Greater(aboard.Count, 0, "somebody got on at the first stop");
        foreach (var a in aboard) Assert.Greater(a.Destination, 0);
        for (int s = 1; s < Stops.Length; s++)
            for (float t = 0; t < 120f; t += 0.1f) shift.Tick(0.1f, Stops[s], 0f, null);
        Assert.AreEqual(0, shift.Aboard, "the terminus empties the bus");
        Assert.Greater(shift.Delivered, 0);
    }

    [Test]
    public void ALongDelayIsComplainedAbout()
    {
        var shift = Shift(true);
        var heard = new List<RiderComplaint>();
        shift.RiderComplained += heard.Add;
        for (float t = 0; t < 120f; t += 0.1f) shift.Tick(0.1f, Stops[0], 0f, null);
        shift.LatenessSec = 1800f;
        for (float t = 0; t < 600f && heard.All(c => c.Reason != ComplaintReason.Late); t += 0.5f) shift.Tick(0.5f, Stops[0] + 50f, 8f, null);
        Assert.IsTrue(heard.Any(c => c.Reason == ComplaintReason.Late));
    }

    [Test]
    public void AResumedShiftFindsTheSameRiders()
    {
        var first = Shift(true);
        var saved = new ShiftCheckpoint();
        first.Capture(saved);
        var again = Shift(true);
        Assert.IsTrue(again.Restore(saved));
        for (int s = 0; s < first.StopCount; s++)
            CollectionAssert.AreEqual(
                first.Waiting(s).Select(a => { RiderBehaviour.TryProfile(a, out var p); return (a.Id, p.Segment, a.Destination); }).ToList(),
                again.Waiting(s).Select(a => { Assert.IsTrue(RiderBehaviour.TryProfile(a, out var p)); return (a.Id, p.Segment, a.Destination); }).ToList(), "stop " + s);
    }
}
