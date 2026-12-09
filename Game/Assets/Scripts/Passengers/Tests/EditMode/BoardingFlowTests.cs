using System;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers.Tests
{
    public class BoardingFlowTests
    {
        [Test] public void Forty_Passengers_Board_In_Under_60s_Even_With_Both_Stations_On_Clunky_Auto()
        {
            var r = new BoardingFlow(24).Run(40, 40, StationRules.ClunkyAutoEfficiency, StationRules.ClunkyAutoEfficiency); Assert.IsTrue(r.IsOk, r.Detail);
            UnityEngine.Debug.Log($"D03 boarding (MODEL, assumed times): 40 pax, both Clunky Auto: {r.Value.DurationSec:0.0} s");
            Assert.Less(r.Value.DurationSec, 60f); Assert.AreEqual(40, r.Value.Boarded); Assert.AreEqual(24, r.Value.Seated); Assert.AreEqual(16, r.Value.Standing); Assert.AreEqual(80, r.Value.FareTotal);
        }

        [Test] public void Manned_Stations_Board_Faster_Than_Clunky_Auto()
        {
            var f = new BoardingFlow(24); float auto = f.Run(40, 40, 0.6f, 0.6f).Value.DurationSec, manned = f.Run(40, 40, 1f, 1f).Value.DurationSec, half = f.Run(40, 40, 1f, 0.6f).Value.DurationSec;
            Assert.Less(manned, half); Assert.Less(half, auto + 1e-3f); Assert.Less(manned, 40f);
        }

        [Test] public void Capacity_Limits_Boarding_And_Refuses_The_Rest()
        {
            var r = new BoardingFlow(10).Run(50, 30, 1f, 1f).Value; Assert.AreEqual(30, r.Boarded); Assert.AreEqual(20, r.Refused); Assert.AreEqual(10, r.Seated); Assert.AreEqual(20, r.Standing);
        }

        [Test] public void Edge_Cases_And_Bad_Input()
        {
            var f = new BoardingFlow(5); var zero = f.Run(0, 10, 1f, 1f); Assert.IsTrue(zero.IsOk); Assert.AreEqual(0f, zero.Value.DurationSec); Assert.AreEqual(0, zero.Value.Boarded);
            Assert.AreEqual(ErrorCode.InvalidArgument, f.Run(-1, 10, 1f, 1f).Code); Assert.AreEqual(ErrorCode.InvalidArgument, f.Run(5, 10, 0f, 1f).Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, f.Run(5, 10, 1f, float.NaN).Code); Assert.AreEqual(ErrorCode.InvalidArgument, f.Run(5, 10, 9f, 1f).Code);
            Assert.AreEqual(0, f.Run(5, 0, 1f, 1f).Value.Boarded); Assert.Throws<ArgumentOutOfRangeException>(() => new BoardingFlow(-1));
        }

        [Test] public void Deterministic() { var a = new BoardingFlow(24).Run(40, 40, 0.6f, 1f).Value; var b = new BoardingFlow(24).Run(40, 40, 0.6f, 1f).Value; Assert.AreEqual(a.DurationSec, b.DurationSec); Assert.AreEqual(a.FareTotal, b.FareTotal); }
    }
}