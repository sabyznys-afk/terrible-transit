using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using TerribleTransit.Contracts.Reference;

namespace TerribleTransit.Contracts.Tests
{
    public sealed class CoreTests
    {
        [Test] public void SplitMix64KnownVector() { Assert.AreEqual(0xE220A8397B1DCDAFUL, new DeterministicRng(0).NextUInt64()); }
        [Test] public void Crc32KnownVector() { var d = Encoding.ASCII.GetBytes("123456789"); Assert.AreEqual(0xCBF43926u, Crc32.Compute(d, 0, d.Length)); }
        [Test] public void RngStreamsAreIndependentButReproducible()
        {
            Assert.AreEqual(DeterministicRng.FromShiftSeed(5, "events").NextUInt64(), DeterministicRng.FromShiftSeed(5, "events").NextUInt64());
            Assert.AreNotEqual(DeterministicRng.FromShiftSeed(5, "events").NextUInt64(), DeterministicRng.FromShiftSeed(5, "pax").NextUInt64());
        }
        [Test] public void NextIntStaysInRange() { var r = new DeterministicRng(3); for (int i = 0; i < 100000; i++) { int v = r.NextInt(7); Assert.That(v >= 0 && v < 7); } }
    }

    public sealed class ProtocolTests
    {
        [Test] public void ValidMessageRoundTrips()
        {
            var b = NetEnvelope.Encode(NetMessageKind.Ping, 65535, 123456u, new byte[] { 1, 2, 3 });
            var r = EnvelopeValidator.Parse(b, 0, b.Length); Assert.That(r.IsOk);
            Assert.AreEqual(NetMessageKind.Ping, r.Value.Kind); Assert.AreEqual(65535, r.Value.Sequence); Assert.AreEqual(123456u, r.Value.Tick); Assert.AreEqual(3, r.Value.PayloadLength);
        }
        [Test] public void RejectsEachMalformationWithSpecificCode()
        {
            var good = NetEnvelope.Encode(NetMessageKind.Ping, 1, 1, new byte[4]);
            Assert.AreEqual(ErrorCode.Malformed, EnvelopeValidator.Parse(good, 0, 5).Code);                     // short
            var bad = (byte[])good.Clone(); bad[0] = 0; Assert.AreEqual(ErrorCode.Malformed, EnvelopeValidator.Parse(bad, 0, bad.Length).Code); // magic
            bad = (byte[])good.Clone(); bad[1] = 99; Assert.AreEqual(ErrorCode.VersionMismatch, EnvelopeValidator.Parse(bad, 0, bad.Length).Code);
            bad = (byte[])good.Clone(); bad[2] = 0xEE; bad[3] = 0x7F; Assert.AreEqual(ErrorCode.Malformed, EnvelopeValidator.Parse(bad, 0, bad.Length).Code); // unknown kind
            bad = (byte[])good.Clone(); bad[4] = 9; Assert.AreEqual(ErrorCode.Malformed, EnvelopeValidator.Parse(bad, 0, bad.Length).Code);       // length lies
            var big = NetEnvelope.Encode(NetMessageKind.Ping, 1, 1, new byte[300]); Assert.AreEqual(ErrorCode.Oversize, EnvelopeValidator.Parse(big, 0, big.Length).Code); // > per-kind cap
            Assert.AreEqual(ErrorCode.Oversize, EnvelopeValidator.Parse(new byte[2000], 0, 2000).Code);
        }
        [Test] public void FuzzNeverThrows()
        {
            var rng = new DeterministicRng(99); int ok = 0;
            for (int i = 0; i < 200000; i++)
            {
                var b = new byte[rng.NextInt(40)]; for (int k = 0; k < b.Length; k++) b[k] = (byte)rng.NextInt(256);
                if (b.Length > 0 && rng.NextInt(2) == 0) b[0] = NetEnvelope.Magic;
                if (b.Length > 1 && rng.NextInt(2) == 0) b[1] = ContractVersion.WireProtocol;
                Assert.DoesNotThrow(() => { if (EnvelopeValidator.Parse(b, 0, b.Length).IsOk) ok++; });
            }
            Assert.Less(ok, 1000, "random bytes should almost never validate");
        }
        [Test] public void SequenceWrapAround() { Assert.IsTrue(SeqMath.IsNewer(2, 65534)); Assert.IsFalse(SeqMath.IsNewer(65534, 2)); Assert.IsFalse(SeqMath.IsNewer(5, 5)); Assert.IsTrue(SeqMath.IsNewer(6, 5)); }
        [Test] public void TokenBucketLimitsBurstAndRefills()
        {
            var b = new TokenBucket(10, 5, 0); int ok = 0; for (int i = 0; i < 20; i++) if (b.TryConsume(0)) ok++;
            Assert.AreEqual(5, ok); Assert.IsFalse(b.TryConsume(0.05)); Assert.IsTrue(b.TryConsume(0.25));
        }
    }

    public sealed class SessionRuleTests
    {
        [Test] public void EveryLiveStateCanReachClosedAndNoneCannotReachShiftStates()
        {
            foreach (SessionState s in Enum.GetValues(typeof(SessionState)))
                Assert.AreEqual(s != SessionState.None && s != SessionState.Closed, SessionRules.CanTransition(s, SessionState.Closed), s.ToString());
            Assert.IsFalse(SessionRules.CanTransition(SessionState.None, SessionState.InShift));
            Assert.IsFalse(SessionRules.CanTransition(SessionState.Lobby, SessionState.Results));
        }
        [Test] public void HostLossOnlyLeadsToRecoveryThenLobby()
        {
            foreach (SessionState to in Enum.GetValues(typeof(SessionState)))
                if (to != SessionState.Closed) Assert.AreEqual(to == SessionState.Recovering, SessionRules.CanTransition(SessionState.HostLost, to), to.ToString());
            Assert.IsTrue(SessionRules.CanTransition(SessionState.Recovering, SessionState.Lobby)); Assert.IsFalse(SessionRules.CanTransition(SessionState.Recovering, SessionState.InShift));
        }
        [Test] public void EveryPlayingStateCanEnterHostLostAndReconnecting()
        {
            foreach (var s in new[] { SessionState.Lobby, SessionState.Loading, SessionState.InShift, SessionState.Results })
            { Assert.IsTrue(SessionRules.CanTransition(s, SessionState.HostLost), s + " host lost"); Assert.IsTrue(SessionRules.CanTransition(s, SessionState.Reconnecting), s + " reconnect"); }
        }
        [Test] public void NoSelfTransitions() { foreach (SessionState s in Enum.GetValues(typeof(SessionState))) Assert.IsFalse(SessionRules.CanTransition(s, s)); }
    }

    public sealed class RejoinTokenTests
    {
        [Test] public void SingleUseExpiryAndRevocation()
        {
            var st = new RejoinTokenStore(1); var p = new PlayerId(7);
            var t1 = st.Issue(p, 0); var t2 = st.Issue(p, 10);
            Assert.AreEqual(ErrorCode.NotFound, st.Redeem(t1.Value, 20).Code, "old token revoked");
            Assert.AreEqual(1, st.LiveCount);
            Assert.That(st.Redeem(t2.Value, 20).IsOk); Assert.AreEqual(ErrorCode.NotFound, st.Redeem(t2.Value, 21).Code, "single use");
            var t3 = st.Issue(p, 0); Assert.AreEqual(ErrorCode.Expired, st.Redeem(t3.Value, RejoinToken.RejoinWindowSeconds * 1000L + 1).Code);
            Assert.AreEqual(ErrorCode.NotFound, st.Redeem(null, 0).Code);
        }
        [Test] public void TokensAreUnguessableLooking() { var st = new RejoinTokenStore(5); var s = new HashSet<string>(); for (ulong i = 1; i < 500; i++) Assert.IsTrue(s.Add(st.Issue(new PlayerId(i), 0).Value)); }
    }

    public sealed class EconomyTests
    {
        [Test] public void ChaosBonusNeverExceeds35PercentIn1MillionRandomFares()
        {
            var e = new EconomyCore(); var r = new DeterministicRng(4);
            for (int i = 0; i < 1000000; i++)
            {
                double b = 10 + r.NextInt(2000), raw = (r.NextFloat() - 0.2) * b * 2;
                var res = e.AwardFare("r" + i, b, raw); Assert.That(res.IsOk);
                Assert.LessOrEqual(res.Value.BonusApplied, b * EconomyConstants.ChaosBonusCap + 1e-9); Assert.GreaterOrEqual(res.Value.BonusApplied, 0);
            }
        }
        [Test] public void DuplicateRewardIdPaysOnce()
        {
            var e = new EconomyCore(); e.AwardFare("s1:3:p9", 100, 10); var again = e.AwardFare("s1:3:p9", 100, 10);
            Assert.IsTrue(again.Value.WasDuplicate); Assert.AreEqual(110, e.Get(Currency.Cash), 1e-9);
        }
        [Test] public void SpendRules() { var e = new EconomyCore(); e.AwardFare("a", 100, 0); Assert.AreEqual(ErrorCode.Denied, e.TrySpend(Currency.Cash, 101, "x").Code); Assert.That(e.TrySpend(Currency.Cash, 100, "x").IsOk); Assert.AreEqual(ErrorCode.InvalidArgument, e.TrySpend(Currency.Cash, -1, "x").Code); }
    }

    public sealed class SaveCrashTests
    {
        private sealed class V1ToV2 : ISaveMigration { public int FromVersion => 1; public int ToVersion => 2; public byte[] Migrate(byte[] p) { var o = new byte[p.Length + 1]; Array.Copy(p, o, p.Length); o[p.Length] = 0xAA; return o; } }

        [Test] public void KillDuringWriteNeverCorruptsAcross200RandomCrashesAtEveryOperationBoundary()
        {
            var rng = new DeterministicRng(2024); int crashes = 0;
            for (int iter = 0; iter < 200; iter++)
            {
                var fs = new MemoryFileSystem(); long t = 1; var svc = new SaveService(fs, 1, () => t++);
                int prior = 1 + rng.NextInt(4); byte[] last = null;
                for (int k = 0; k < prior; k++) { last = new byte[1 + rng.NextInt(50)]; for (int j = 0; j < last.Length; j++) last[j] = (byte)rng.NextInt(256); Assert.That(svc.WriteCheckpoint("co", last).IsOk); }
                var next = new byte[1 + rng.NextInt(50)]; for (int j = 0; j < next.Length; j++) next[j] = (byte)rng.NextInt(256);
                fs.OpCount = 0; fs.CrashAfterOps = rng.NextInt(12);
                bool crashed = false; try { svc.WriteCheckpoint("co", next); } catch (SimulatedCrash) { crashed = true; } catch (System.IO.IOException) { crashed = true; }
                // WriteCheckpoint catches IOException and returns Io; treat that as crash too
                if (!crashed && fs.OpCount >= fs.CrashAfterOps) crashed = true;
                if (crashed) crashes++;
                fs.CrashAfterOps = -1;
                var after = new SaveService(fs, 1, () => t++);                         // "reboot"
                var l = after.LoadCompany("co");
                Assert.That(l.IsOk, $"iter {iter} crashAfter {fs.CrashAfterOps}: load failed {l.Code} {l.Detail}");
                bool isOld = l.Value.Payload.AsSpan().SequenceEqual(last), isNew = l.Value.Payload.AsSpan().SequenceEqual(next);
                Assert.That(isOld || isNew, $"iter {iter}: loaded payload is neither previous nor new");
                Assert.That(after.WriteCheckpoint("co", new byte[] { 1 }).IsOk, "service must remain writable after a crash");
            }
            Assert.Greater(crashes, 50, "test must actually exercise crashes");
        }

        [Test] public void ExhaustiveCrashPointSweep()
        {
            for (int n = 0; n < 12; n++)
            {
                var fs = new MemoryFileSystem(); long t = 1; var svc = new SaveService(fs, 1, () => t++);
                svc.WriteCheckpoint("co", new byte[] { 1 }); svc.WriteCheckpoint("co", new byte[] { 2 });
                fs.OpCount = 0; fs.CrashAfterOps = n; try { svc.WriteCheckpoint("co", new byte[] { 3 }); } catch (System.IO.IOException) { }
                fs.CrashAfterOps = -1; var l = new SaveService(fs, 1, () => t++).LoadCompany("co");
                Assert.That(l.IsOk, "crash point " + n); Assert.That(l.Value.Payload[0] == 2 || l.Value.Payload[0] == 3, "crash point " + n + " payload " + l.Value.Payload[0]);
            }
        }

        [Test] public void MigrationChainAndFutureVersionProtection()
        {
            var fs = new MemoryFileSystem(); long t = 1;
            new SaveService(fs, 1, () => t++).WriteCheckpoint("co", new byte[] { 5 });
            var v2 = new SaveService(fs, 2, () => t++); v2.RegisterMigration(new V1ToV2());
            var l = v2.LoadCompany("co"); Assert.That(l.IsOk); CollectionAssert.AreEqual(new byte[] { 5, 0xAA }, l.Value.Payload); Assert.AreEqual(1, l.Value.MigratedFrom);
            Assert.AreEqual(ErrorCode.Unsupported, new SaveService(fs, 3, () => t++).LoadCompany("co").Code, "migration gap reported, not guessed");
            v2.WriteCheckpoint("co", new byte[] { 9 });
            var old = new SaveService(fs, 1, () => t++);
            Assert.AreEqual(ErrorCode.Unsupported, old.LoadCompany("co").Code); Assert.AreEqual(ErrorCode.Denied, old.WriteCheckpoint("co", new byte[] { 1 }).Code, "old build must not overwrite newer save");
        }

        [Test] public void AllFilesCorruptReportsCorruptNotEmpty()
        {
            var fs = new MemoryFileSystem(); long t = 1; var s = new SaveService(fs, 1, () => t++);
            s.WriteCheckpoint("co", new byte[] { 1 }); s.WriteCheckpoint("co", new byte[] { 2 });
            foreach (var k in new List<string>(fs.Files.Keys)) fs.Files[k] = new byte[] { 1, 2, 3 };
            Assert.AreEqual(ErrorCode.Corrupt, s.LoadCompany("co").Code);
        }

        [Test] public void RestoreBackup()
        {
            var fs = new MemoryFileSystem(); long t = 1; var s = new SaveService(fs, 1, () => t++);
            s.WriteCheckpoint("co", new byte[] { 1 }); s.WriteCheckpoint("co", new byte[] { 2 });
            Assert.That(s.Restore("co", 1).IsOk); Assert.AreEqual(1, s.LoadCompany("co").Value.Payload[0]); Assert.AreEqual(ErrorCode.InvalidArgument, s.Restore("co", 4).Code);
        }
    }

    public sealed class NetworkEmulationTests
    {
        [Test] public void UnreliableLossMatchesConfiguredWithin10Percent()
        {
            var n = new LoopbackNetwork { LossPercent = 20 }; var h = n.CreateEndpoint(); var c = n.CreateEndpoint();
            h.StartHost(TransportConfig.Default); c.Connect(h.LocalPeerId, TransportConfig.Default); for (int i = 0; i < 5; i++) { h.Poll(); c.Poll(); }
            int got = 0; h.DataReceived += (p, ch, s) => got++;
            for (int i = 0; i < 10000; i++) c.Send(h.LocalPeerId, NetChannel.Unreliable, new ArraySegment<byte>(new byte[] { 1 }));
            for (int i = 0; i < 5; i++) { h.Poll(); c.Poll(); }
            double lossObserved = 100.0 * (10000 - got) / 10000; Assert.That(lossObserved, Is.EqualTo(20).Within(2.0));
        }
        [Test] public void ReliableSurvivesLossAndLatency()
        {
            var n = new LoopbackNetwork { LossPercent = 30, LatencyPolls = 4 }; var h = n.CreateEndpoint(); var c = n.CreateEndpoint();
            h.StartHost(TransportConfig.Default); c.Connect(h.LocalPeerId, TransportConfig.Default); for (int i = 0; i < 30; i++) { h.Poll(); c.Poll(); }
            int got = 0; h.DataReceived += (p, ch, s) => got++;
            for (int i = 0; i < 500; i++) c.Send(h.LocalPeerId, NetChannel.ReliableOrdered, new ArraySegment<byte>(new byte[] { 1 }));
            for (int i = 0; i < 30; i++) { h.Poll(); c.Poll(); }
            Assert.AreEqual(500, got);
        }
        [Test] public void SilentCrashIsDetectedAsTimeout()
        {
            var n = new LoopbackNetwork(); var h = n.CreateEndpoint(); var c = n.CreateEndpoint(); var cfg = TransportConfig.Default; cfg.IdleTimeoutMs = 1000;
            h.StartHost(cfg); c.Connect(h.LocalPeerId, cfg); for (int i = 0; i < 5; i++) { h.Poll(); c.Poll(); }
            DisconnectReason? why = null; h.PeerDisconnected += (p, r) => why = r;
            c.SimulateCrash(); for (int i = 0; i < 60; i++) h.Poll();
            Assert.AreEqual(DisconnectReason.Timeout, why); Assert.AreEqual(0, h.ConnectedPeerCount);
        }
        [Test] public void ConnectToMissingHostFailsAsEventNotException()
        {
            var n = new LoopbackNetwork(); var c = n.CreateEndpoint(); DisconnectReason? why = null; c.PeerDisconnected += (p, r) => why = r;
            Assert.That(c.Connect(999, TransportConfig.Default).IsOk); c.Poll(); Assert.AreEqual(DisconnectReason.TransportError, why); Assert.AreEqual(TransportState.Idle, c.State);
        }
        [Test] public void ThirdClientBeyondMaxPeersIsRefused()
        {
            var n = new LoopbackNetwork(); var h = n.CreateEndpoint(); var cfg = TransportConfig.Default; cfg.MaxPeers = 2; h.StartHost(cfg);
            var cs = new List<LoopbackTransport>(); DisconnectReason? refused = null;
            for (int i = 0; i < 3; i++) { var c = n.CreateEndpoint(); if (i == 2) c.PeerDisconnected += (p, r) => refused = r; c.Connect(h.LocalPeerId, cfg); cs.Add(c); }
            for (int i = 0; i < 10; i++) { h.Poll(); foreach (var c in cs) c.Poll(); }
            Assert.AreEqual(2, h.ConnectedPeerCount); Assert.AreEqual(DisconnectReason.Remote, refused);
        }
    }
}
