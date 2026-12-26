using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;

namespace TerribleTransit.Multiplayer.Tests
{
    /// <summary>A16: people join, leave and drop while forty passengers board.</summary>
    public class BoardingTrialTests
    {
        const int Trials = 200, Riders = 40;

        [Test] public void Join_Leave_Disconnect_During_Boarding_Loses_And_Duplicates_Nobody()
        {
            int joins = 0, leaves = 0, crashes = 0, rejoins = 0, drivenOff = 0, snapshots = 0;
            for (int trial = 0; trial < Trials; trial++)
            {
                var rng = new Random(trial);
                var rig = new ShiftRig(new[] { 2, 4, 8 }[trial % 3], (ulong)trial + 1, Riders, new[] { 100f, 400f });
                if (rig.Live.Any()) rig.Claim(rig.Live.First().Session.LocalPlayer, StationId.DoorOperator);
                rig.Run(60, () => rig.Shift.Boarding);
                Assert.IsTrue(rig.Shift.Boarding, "trial " + trial + ": boarding has begun");
                var tokens = new List<RejoinToken>();
                for (int step = 0; step < 120; step++)
                {
                    if (rng.Next(12) == 0)
                    {
                        var live = rig.Live.ToList();
                        switch (rng.Next(5))
                        {
                            case 0: if (live.Count < 7) { rig.Join(); joins++; } break;
                            case 1: if (live.Count > 0) { rig.Leave(live[rng.Next(live.Count)]); leaves++; } break;
                            case 2: if (live.Count > 0) { var c = live[rng.Next(live.Count)]; rig.Crash(c); if (c.Token.HasValue) tokens.Add(c.Token.Value); crashes++; } break;
                            case 3: if (tokens.Count > 0 && live.Count < 7) { rig.Rejoin(tokens[0]); tokens.RemoveAt(0); rejoins++; } break;
                            case 4: if (rng.Next(6) == 0) { rig.Speed = 5f; rig.Step(); rig.Speed = 0f; drivenOff++; } break;      // somebody touches the throttle
                        }
                    }
                    rig.Step();
                    var wrong = rig.Conservation(Riders);
                    if (wrong != null) Assert.Fail("trial " + trial + " step " + step + ": " + wrong);
                }
                // let the door finish and the last snapshot arrive
                rig.Run(600, () => !rig.Shift.Boarding);
                rig.Run(8);
                Assert.IsNull(rig.Conservation(Riders), "trial " + trial);
                Assert.AreEqual(Riders - rig.Shift.Boardings.CountIn(TerribleTransit.Passengers.Berth.Alighted), rig.Host.View.Passengers.Count, "trial " + trial);   // some get off angry
                rig.Flush();      // a rider may have walked out on the very last tick: compare against one snapshot of this instant, as Healthy() does
                foreach (var c in rig.Live)
                {
                    if (c.Wire == null) continue;      // refused (the seats of the dropped were still held)
                    Assert.IsNull(rig.Mismatch(c), "trial " + trial); snapshots++;
                }
            }
            TestContext.WriteLine($"{Trials} trials: {joins} joins, {leaves} leaves, {crashes} crashes, {rejoins} rejoins, {drivenOff} drive-offs, {snapshots} client views compared");
            Assert.Greater(joins, 100); Assert.Greater(leaves, 100); Assert.Greater(crashes, 100); Assert.Greater(snapshots, 200);
        }
    }
}
