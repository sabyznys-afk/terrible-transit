using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Net.Tests
{
    public class NetEmulationHarnessTests
    {
        [TestCase(20f, 0f)] [TestCase(60f, 1f)] [TestCase(100f, 3f)] [TestCase(150f, 5f)] [TestCase(200f, 8f)] [TestCase(250f, 10f)]
        public void Measured_Rtt_And_Loss_Match_Configured_Within_10_Percent(float rtt, float loss)
        {
            var r = NetEmulationHarness.Measure(new NetProfile(rtt, loss)); Assert.IsTrue(r.IsOk, r.Detail); var m = r.Value;
            Assert.That(m.RttMs, Is.EqualTo(rtt).Within(rtt * 0.10), "measured RTT");
            if (loss > 0f) Assert.That(m.LossPercent, Is.EqualTo(loss).Within(loss * 0.10), "measured loss (relative 10 percent)"); else Assert.AreEqual(0, m.LossPercent);
            Assert.That(m.ReportedRttMs, Is.EqualTo(rtt).Within(rtt * 0.10 + 1f), "transport-reported RTT");
        }

        [Test] public void Rejects_Out_Of_Range_Profiles_And_Bad_Packet_Counts()
        {
            Assert.AreEqual(ErrorCode.InvalidArgument, NetEmulationHarness.Measure(new NetProfile(10f, 0f)).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, NetEmulationHarness.Measure(new NetProfile(100f, 11f)).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, NetEmulationHarness.Measure(NetProfile.Good, 5).Code);
            Assert.IsTrue(NetProfile.Awful.InRange && NetProfile.Lan.InRange && NetProfile.Poor.InRange);
        }

        [Test] public void OverlayLine_Formats() { var r = NetEmulationHarness.Measure(NetProfile.Poor, 2000).Value; StringAssert.Contains("rtt 150", NetEmulationHarness.OverlayLine(r)); }
    }
}