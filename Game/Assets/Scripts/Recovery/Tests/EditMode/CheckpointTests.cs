using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Recovery.EditModeTests
{
    public sealed class CheckpointTests
    {
        internal static ShiftCheckpoint Sample(string shift = "s1", int sequence = 1, int passengers = 3)
        {
            var c = new ShiftCheckpoint
            {
                ShiftId = shift, Sequence = sequence, Bus = 2, Route = 1, Level = 7, Leg = 1, ChaosBonus = 0.2f,
                ElapsedSec = 93.5f, LegProgress01 = 0.4f, PriorAngry = 2, PriorMissed = 1,
                EarlierStops = 5, EarlierMissed = 1, EarlierDelivered = 9, EarlierLeftAngry = 2, EarlierMistakes = 3, EarlierFares = 18,
                RouteDistanceM = 412.5f, X = -3f, Z = 8f, YawDegrees = 90f,
                StopDone = new[] { true, true, false, false }, Delivered = 4, LeftAngry = 1, Missed = 1, Fares = 12, DisputesLost = 1, Mistakes = 2,
                Heat = 71f, Fuel = 55f, Tyres = 80f, FuseBlown = true
            };
            c.Wear[1] = 33f;
            for (int i = 1; i <= passengers; i++) c.Passengers.Add(new CheckpointPassenger { Id = i, Archetype = "carl", Stop = i % 2 == 0 ? 2 : -1, Mood = 0.5f, OwesFare = i % 2 != 0 });
            c.Luggage.Add(new CheckpointLuggage { Id = 1, MassKg = 10f, HeightM = 0.4f, Strapped = true });
            c.DeliveredTypes.Add("carl");
            return c;
        }

        [Test]
        public void Crash_Damage_Survives_A_Checkpoint_And_An_Older_One_Still_Reads()
        {
            var checkpoint = new ShiftCheckpoint { ShiftId = "s", Body = new byte[] { 1, 2, 3 } };
            Assert.IsTrue(ShiftCheckpoint.TryDecode(checkpoint.Encode(0), out var back));
            CollectionAssert.AreEqual(checkpoint.Body, back.Body);
            checkpoint.Body = new byte[0];
            var now = SaveEnvelope.Decode(checkpoint.Encode(0)).Value.payload;
            var old = new byte[now.Length - sizeof(int)];
            System.Array.Copy(now, old, old.Length);
            Assert.IsTrue(ShiftCheckpoint.TryDecode(SaveEnvelope.Encode(ShiftCheckpoint.OldestFormatVersion, 1, 0, old), out back), "a version 6 checkpoint");
            Assert.AreEqual(0, back.Body.Length);
        }

        [Test] public void Round_trip_keeps_every_field()
        {
            var a = Sample();
            Assert.IsTrue(ShiftCheckpoint.TryDecode(a.Encode(1000), out var b));
            CollectionAssert.AreEqual(a.Encode(1000), b.Encode(1000));
            Assert.AreEqual(7, b.Level); Assert.AreEqual(93.5f, b.ElapsedSec); Assert.AreEqual(3, b.Passengers.Count);
            Assert.AreEqual(2, b.Passengers[1].Stop); Assert.IsTrue(b.Passengers[0].OwesFare); Assert.AreEqual(33f, b.Wear[1]);
            CollectionAssert.AreEqual(a.StopDone, b.StopDone);
        }

        [Test] public void The_seed_and_hash_of_a_generated_route_survive()
        {
            var a = Sample(); a.RouteSeed = 123456789; a.RouteHash = "b18e041dc73877fe"; a.Trouble = new byte[] { 3, 1, 4 };
            Assert.IsTrue(ShiftCheckpoint.TryDecode(a.Encode(1000), out var b));
            CollectionAssert.AreEqual(a.Trouble, b.Trouble);
            Assert.AreEqual(123456789, b.RouteSeed);
            Assert.AreEqual("b18e041dc73877fe", b.RouteHash);
        }

        [Test] public void Stowed_cases_of_earlier_legs_and_of_this_one_survive()
        {
            var a = Sample(); a.EarlierStowed = 4; a.StowedBags.Add(1); a.StowedBags.Add(3);
            Assert.IsTrue(ShiftCheckpoint.TryDecode(a.Encode(1000), out var b));
            Assert.AreEqual(4, b.EarlierStowed);
            CollectionAssert.AreEqual(new[] { 1, 3 }, b.StowedBags);
        }

        [Test] public void Damaged_or_hostile_bytes_are_refused_without_throwing()
        {
            var good = Sample().Encode(1);
            Assert.IsFalse(ShiftCheckpoint.TryDecode(null, out _));
            for (int cut = 0; cut < good.Length; cut += 7) { var t = new byte[cut]; Array.Copy(good, t, cut); Assert.IsFalse(ShiftCheckpoint.TryDecode(t, out _), "cut " + cut); }
            var bad = (byte[])good.Clone(); bad[bad.Length - 3] ^= 0x40;
            Assert.IsFalse(ShiftCheckpoint.TryDecode(bad, out _));
            var rng = new DeterministicRng(5);
            for (int n = 0; n < 500; n++)
            {
                var junk = new byte[rng.NextInt(200)]; for (int i = 0; i < junk.Length; i++) junk[i] = (byte)rng.NextInt(256);
                // a valid envelope around junk: the body parser has to hold on its own
                Assert.DoesNotThrow(() => ShiftCheckpoint.TryDecode(SaveEnvelope.Encode(ShiftCheckpoint.FormatVersion, 1, 0, junk), out _));
            }
        }

        static void Feed(CheckpointMirror m, ShiftCheckpoint c, ushort transfer)
        {
            foreach (var chunk in CheckpointChunks.Split(c.Encode(1), transfer)) { Assert.LessOrEqual(chunk.Length, EnvelopeValidator.MaxChunkPayload); m.Accept(chunk); }
        }

        [Test] public void The_mirror_keeps_the_newest_complete_checkpoint()
        {
            var m = new CheckpointMirror();
            Feed(m, Sample(sequence: 5), 1); Assert.AreEqual(5, m.Latest.Sequence);
            Feed(m, Sample(sequence: 4), 2); Assert.AreEqual(5, m.Latest.Sequence, "a stale one never replaces a newer one");
            Feed(m, Sample(sequence: 6), 3); Assert.AreEqual(6, m.Latest.Sequence);
            Feed(m, Sample("s2", 1), 4); Assert.AreEqual("s2", m.Latest.ShiftId, "a new shift starts its own count");
            var big = CheckpointChunks.Split(Sample("s2", 9, 200).Encode(1), 5);
            Assert.Greater(big.Count, 1);
            for (int i = 0; i < big.Count - 1; i++) Assert.IsFalse(m.Accept(big[i]));
            Assert.AreEqual(1, m.Latest.Sequence, "half a checkpoint changes nothing");
            Assert.IsTrue(m.Accept(big[big.Count - 1])); Assert.AreEqual(200, m.Latest.Passengers.Count);
            Assert.IsFalse(m.Accept(new byte[] { 1 })); Assert.IsFalse(m.Accept(null)); Assert.IsFalse(m.Accept(new byte[] { 0, 0, 9, 2, 1 }));
        }

        [Test] public void A_finished_shift_leaves_nothing_to_resume()
        {
            var m = new CheckpointMirror();
            Feed(m, Sample(sequence: 1), 1);
            var end = Sample(sequence: 2); end.Finished = true; Feed(m, end, 2);
            Assert.IsNull(m.Latest);
        }
    }
}
