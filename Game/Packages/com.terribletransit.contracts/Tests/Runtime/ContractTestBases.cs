// Abstract contract fixtures. A real implementation passes by deriving a concrete fixture that supplies a factory.
// These run in plain .NET (Tests/Contracts.DotNet) AND in Unity Test Framework (same NUnit API) - keep them engine-free.
using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace TerribleTransit.Contracts.Tests
{
    public abstract class TransportContractTests
    {
        /// <summary>Create a connected-capable pair and a pump that advances both (calls Poll on each) one step.</summary>
        protected abstract void CreatePair(out ITransportAdapter host, out ITransportAdapter client, out Action pump);
        private static void Pump(Action pump, int n = 10) { for (int i = 0; i < n; i++) pump(); }

        [Test] public void HostStartsRunning()
        {
            CreatePair(out var h, out _, out var pump);
            Assert.That(h.StartHost(TransportConfig.Default).IsOk);
            Assert.AreEqual(TransportState.Running, h.State); Assert.IsTrue(h.IsHost); Assert.AreNotEqual(0UL, h.LocalPeerId);
            Assert.AreEqual(ErrorCode.InvalidState, h.StartHost(TransportConfig.Default).Code, "second StartHost");
        }

        [Test] public void ClientConnectsAndBothSidesAreNotified()
        {
            CreatePair(out var h, out var c, out var pump);
            h.StartHost(TransportConfig.Default);
            ulong hostSaw = 0, clientSaw = 0;
            h.PeerConnected += p => hostSaw = p; c.PeerConnected += p => clientSaw = p;
            Assert.That(c.Connect(h.LocalPeerId, TransportConfig.Default).IsOk);
            Pump(pump);
            Assert.AreEqual(c.LocalPeerId, hostSaw); Assert.AreEqual(h.LocalPeerId, clientSaw);
            Assert.AreEqual(TransportState.Running, c.State);
        }

        [Test] public void ReliableOrderedDeliversAllExactlyOnceInOrder()
        {
            CreatePair(out var h, out var c, out var pump);
            h.StartHost(TransportConfig.Default); c.Connect(h.LocalPeerId, TransportConfig.Default); Pump(pump);
            var got = new List<int>(); h.DataReceived += (p, ch, seg) => got.Add(seg.Array[seg.Offset]);
            for (int i = 0; i < 100; i++) Assert.That(c.Send(h.LocalPeerId, NetChannel.ReliableOrdered, new ArraySegment<byte>(new[] { (byte)i })).IsOk);
            Pump(pump, 20);
            Assert.AreEqual(100, got.Count); for (int i = 0; i < 100; i++) Assert.AreEqual(i, got[i]);
        }

        [Test] public void SendCopiesPayloadBeforeReturning()
        {
            CreatePair(out var h, out var c, out var pump);
            h.StartHost(TransportConfig.Default); c.Connect(h.LocalPeerId, TransportConfig.Default); Pump(pump);
            byte seen = 0; h.DataReceived += (p, ch, s) => seen = s.Array[s.Offset];
            var buf = new byte[] { 7 }; c.Send(h.LocalPeerId, NetChannel.ReliableOrdered, new ArraySegment<byte>(buf)); buf[0] = 99; Pump(pump);
            Assert.AreEqual(7, seen);
        }

        [Test] public void OversizeAndUnknownPeerAreErrorsNotExceptions()
        {
            CreatePair(out var h, out var c, out var pump);
            h.StartHost(TransportConfig.Default); c.Connect(h.LocalPeerId, TransportConfig.Default); Pump(pump);
            Assert.AreEqual(ErrorCode.Oversize, c.Send(h.LocalPeerId, NetChannel.ReliableOrdered, new ArraySegment<byte>(new byte[5000])).Code);
            Assert.AreEqual(ErrorCode.NotFound, c.Send(424242, NetChannel.ReliableOrdered, new ArraySegment<byte>(new byte[1])).Code);
        }

        [Test] public void ConnectWhileNotIdleIsInvalidState()
        {
            CreatePair(out var h, out var c, out var pump);
            h.StartHost(TransportConfig.Default);
            Assert.AreEqual(ErrorCode.InvalidState, h.Connect(1, TransportConfig.Default).Code);
        }

        [Test] public void ShutdownIsIdempotentAndNotifiesPeer()
        {
            CreatePair(out var h, out var c, out var pump);
            h.StartHost(TransportConfig.Default); c.Connect(h.LocalPeerId, TransportConfig.Default); Pump(pump);
            DisconnectReason? why = null; c.PeerDisconnected += (p, r) => why = r;
            h.Shutdown(); h.Shutdown(); Pump(pump);
            Assert.AreEqual(DisconnectReason.HostShutdown, why); Assert.AreEqual(TransportState.Idle, h.State);
        }

        [Test] public void HostRejectsBeyondMaxPeers()
        {
            CreatePair(out var h, out var c, out var pump);
            var cfg = TransportConfig.Default; cfg.MaxPeers = 1;
            h.StartHost(cfg); c.Connect(h.LocalPeerId, cfg); Pump(pump);
            Assert.AreEqual(1, h.ConnectedPeerCount);
        }
    }

    public abstract class BodyBudgetContractTests
    {
        protected abstract IBodyBudget Create();

        [Test] public void FillsEachKindToItsCapThenRefusesEqualPriority()
        {
            var b = Create(); int id = 0;
            foreach (BodyKind k in Enum.GetValues(typeof(BodyKind)))
            {
                for (int i = 0; i < BodyBudgetLimits.For(k); i++) Assert.IsTrue(b.TryAcquire(k, id++, 5, out var ev) && ev == -1);
                Assert.IsFalse(b.TryAcquire(k, id++, 5, out _), "tie must not evict");
            }
            Assert.AreEqual(BodyBudgetLimits.Total, b.DynamicRoots);
        }

        [Test] public void HigherPriorityEvictsLowestAndFiresDemoted()
        {
            var b = Create(); var demoted = new List<int>(); b.Demoted += (i, k) => demoted.Add(i);
            for (int i = 0; i < 12; i++) b.TryAcquire(BodyKind.ActivePassenger, i, i, out _);      // priorities 0..11
            Assert.IsTrue(b.TryAcquire(BodyKind.ActivePassenger, 100, 50, out int evicted));
            Assert.AreEqual(0, evicted); CollectionAssert.AreEqual(new[] { 0 }, demoted);
            Assert.IsFalse(b.IsDynamic(0)); Assert.IsTrue(b.IsDynamic(100)); Assert.AreEqual(12, b.Count(BodyKind.ActivePassenger));
        }

        [Test] public void ReleaseIsIdempotent()
        {
            var b = Create(); b.TryAcquire(BodyKind.LooseObject, 1, 0, out _); b.Release(1); b.Release(1); b.Release(999);
            Assert.AreEqual(0, b.DynamicRoots);
        }

        [Test] public void RandomOperationsNeverBreakInvariant()
        {
            var b = Create(); var rng = new DeterministicRng(12345);
            for (int step = 0; step < 20000; step++)
            {
                int id = rng.NextInt(200);
                if (rng.NextInt(3) == 0) b.Release(id);
                else b.TryAcquire((BodyKind)rng.NextInt(3), id, rng.NextInt(10), out _);
                Assert.LessOrEqual(b.DynamicRoots, BodyBudgetLimits.Total);
                int sum = 0; foreach (BodyKind k in Enum.GetValues(typeof(BodyKind))) { int c = b.Count(k); Assert.LessOrEqual(c, BodyBudgetLimits.For(k)); sum += c; }
                Assert.AreEqual(sum, b.DynamicRoots);
            }
        }
    }

    public abstract class SaveServiceContractTests
    {
        protected abstract ISaveService Create(out Action corruptPrimary);

        [Test] public void RoundTripAndCounterIncrements()
        {
            var s = Create(out _);
            Assert.AreEqual(ErrorCode.NotFound, s.LoadCompany("co1").Code);
            Assert.That(s.WriteCheckpoint("co1", new byte[] { 1, 2, 3 }).IsOk); Assert.That(s.WriteCheckpoint("co1", new byte[] { 4, 5 }).IsOk);
            var l = s.LoadCompany("co1"); Assert.That(l.IsOk); CollectionAssert.AreEqual(new byte[] { 4, 5 }, l.Value.Payload); Assert.AreEqual(2, l.Value.CheckpointCounter); Assert.IsFalse(l.Value.RecoveredFromBackup);
        }

        [Test] public void CorruptPrimaryFallsBackToBackup()
        {
            var s = Create(out var corrupt);
            s.WriteCheckpoint("co1", new byte[] { 1 }); s.WriteCheckpoint("co1", new byte[] { 2 });
            corrupt();
            var l = s.LoadCompany("co1"); Assert.That(l.IsOk, l.Detail); CollectionAssert.AreEqual(new byte[] { 1 }, l.Value.Payload); Assert.IsTrue(l.Value.RecoveredFromBackup);
        }

        [Test] public void StaleMirrorIsRejected()
        {
            var s = Create(out _);
            Assert.That(s.WriteMirror("co1", new byte[] { 9 }, 5).IsOk);
            Assert.AreEqual(ErrorCode.Duplicate, s.WriteMirror("co1", new byte[] { 8 }, 5).Code);
            Assert.AreEqual(ErrorCode.Duplicate, s.WriteMirror("co1", new byte[] { 8 }, 4).Code);
            Assert.That(s.WriteMirror("co1", new byte[] { 7 }, 6).IsOk);
            CollectionAssert.AreEqual(new byte[] { 7 }, s.LoadMirror("co1").Value);
        }
    }

    public abstract class EventDirectorContractTests
    {
        protected abstract IEventDirector Create();
        protected static List<EventDefinition> Defs() { var l = new List<EventDefinition>(); for (int i = 0; i < 12; i++) l.Add(new EventDefinition { Id = "ev" + i.ToString("00"), Weight = 1 + i % 3, CooldownSeconds = 5, DurationMin = 3, DurationMax = 8, BudgetCost = 0.5f, CanOverlap = i % 2 == 0 }); return l; }
        protected static ulong Run(IEventDirector d, int seed, int ticks = 3000)
        {
            d.RegisterDefinitions(Defs());
            d.BeginShift(new ShiftParams { ShiftSeed = seed, ChaosDial = 0.6f, FriendlyForce = 0.2f, PlayerCount = 4, Stage = 2, PassengerCount = 24, ShiftSeconds = 900 });
            for (int i = 0; i < ticks; i++) d.Tick(1f / 30f);
            return d.StreamHash;
        }

        [Test] public void SameSeedSameStreamAcross1000Seeds()
        {
            var distinct = new HashSet<ulong>();
            for (int seed = 0; seed < 1000; seed++)
            {
                ulong a = Run(Create(), seed, 600), b = Run(Create(), seed, 600);
                Assert.AreEqual(a, b, "seed " + seed); distinct.Add(a);
            }
            Assert.Greater(distinct.Count, 950, "different seeds should almost always differ");
        }

        [Test] public void LifecycleErrors()
        {
            var d = Create();
            Assert.AreEqual(ErrorCode.InvalidState, d.ForceRecovery(RecoveryKind.RestStop, "x").Code);
            d.RegisterDefinitions(Defs());
            Assert.AreEqual(ErrorCode.Duplicate, d.RegisterDefinitions(new[] { new EventDefinition { Id = "ev00" } }).Code);
            Assert.That(d.BeginShift(new ShiftParams { ShiftSeed = 1, ChaosDial = 0.5f, PlayerCount = 4, Stage = 1 }).IsOk);
            Assert.AreEqual(ErrorCode.InvalidState, d.BeginShift(new ShiftParams { ShiftSeed = 2, PlayerCount = 4, Stage = 1 }).Code);
            d.EndShift(); d.EndShift();
        }

        [Test] public void ForceRecoveryClearsActiveEventsAndAlwaysSucceedsDuringShift()
        {
            var d = Create(); d.RegisterDefinitions(Defs());
            d.BeginShift(new ShiftParams { ShiftSeed = 9, ChaosDial = 1f, PlayerCount = 6, Stage = 3 });
            for (int i = 0; i < 2000 && d.ActiveEvents.Count == 0; i++) d.Tick(1f / 30f);
            Assert.Greater(d.ActiveEvents.Count, 0, "scenario needs an active event");
            bool fired = false; d.RecoveryForced += (k, r) => fired = true;
            Assert.That(d.ForceRecovery(RecoveryKind.TowAndFine, "stuck").IsOk); Assert.AreEqual(0, d.ActiveEvents.Count); Assert.IsTrue(fired);
        }

        [Test] public void UpcomingPreviewDoesNotAdvanceStream()
        {
            var a = Create(); var b = Create(); a.RegisterDefinitions(Defs()); b.RegisterDefinitions(Defs());
            var p = new ShiftParams { ShiftSeed = 77, ChaosDial = 0.7f, PlayerCount = 4, Stage = 2 };
            a.BeginShift(p); b.BeginShift(p);
            for (int i = 0; i < 1500; i++) { var _ = a.UpcomingEventIds; a.Tick(1f / 30f); b.Tick(1f / 30f); }
            Assert.AreEqual(b.StreamHash, a.StreamHash);
        }
    }

    public abstract class PlatformContractTests
    {
        protected abstract IPlatformService Create();
        [Test] public void AchievementUnlockIsIdempotent()
        {
            var p = Create(); Assert.AreEqual(ErrorCode.InvalidState, p.UnlockAchievement("a").Code); p.Initialize();
            Assert.That(p.UnlockAchievement("a").IsOk); Assert.That(p.UnlockAchievement("a").IsOk); Assert.IsTrue(p.IsAchievementUnlocked("a").Value); Assert.IsFalse(p.IsAchievementUnlocked("b").Value);
        }
        [Test] public void CloudNeverOverwritesSilently()
        {
            var p = Create(); p.Initialize(); CloudConflict? seen = null; p.CloudConflictDetected += c => seen = c;
            Assert.That(p.CloudWrite("profile", new byte[] { 1 }).IsOk);
            ((Reference.MockPlatform)p).SimulateRemoteChange("profile", new byte[] { 2 });         // another machine wrote
            Assert.AreEqual(ErrorCode.Conflict, p.CloudWrite("profile", new byte[] { 3 }).Code); Assert.IsNotNull(seen);
            Assert.That(p.ResolveConflict("profile", CloudChoice.KeepRemote).IsOk);
            CollectionAssert.AreEqual(new byte[] { 2 }, p.CloudRead("profile").Value); Assert.IsTrue(((Reference.MockPlatform)p).HasConflictBackup("profile"));
        }
    }

    public abstract class RouteSourceContractTests
    {
        protected abstract IRouteSource Create(int chunks);
        [Test] public void IndexAndClampBehaviour()
        {
            var r = Create(3);
            Assert.AreEqual(ErrorCode.NotFound, r.GetChunk(3).Code); Assert.AreEqual(ErrorCode.NotFound, r.GetChunk(-1).Code); Assert.That(r.GetChunk(2).IsOk);
            Assert.DoesNotThrow(() => { r.Sample(-5, -1f); r.Sample(99, 9f); r.StopPositions(99); });
            Assert.AreEqual(r.Sample(1, 0.25f).Position, r.SampleCenterline(1, 0.25f));
            Assert.AreEqual(3 * RouteConstants.ChunkLengthMeters, r.TotalLengthMeters, 1e-3);
        }
        [Test] public void ContinuityAcrossChunkBoundary()
        {
            var r = Create(3);
            var end = r.Sample(0, 1f).Position; var start = r.Sample(1, 0f).Position;
            Assert.Less((end - start).SqrMagnitude, 0.01f * 0.01f, "gap must be < 1 cm");
        }
        [Test] public void StreamingIsIdempotent()
        {
            var r = Create(2); Assert.That(r.EnsureLoaded(0).IsOk); Assert.That(r.EnsureLoaded(0).IsOk); Assert.IsTrue(r.IsLoaded(0)); r.Release(0); r.Release(0); Assert.IsFalse(r.IsLoaded(0));
            Assert.AreEqual(ErrorCode.NotFound, r.EnsureLoaded(5).Code);
        }
    }
}
