using System;
using System.Collections.Generic;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations.Tests
{
    public class DriverLogicTests
    {
        [Test] public void Manned_Follows_Input_Auto_Cruises_At_60_Percent_Of_Limit()
        {
            var d = new DriverLogic(); Assert.AreEqual(25f, d.Compute(new DriverInput { Throttle = 0.5f }, 15f, 1f).TargetSpeedMps, 1e-3f);
            var a = d.Compute(new DriverInput { Throttle = 1f, Steer = 1f }, 15f, 0.6f); Assert.AreEqual(9f, a.TargetSpeedMps, 1e-3f); Assert.AreEqual(0f, a.Steer);
        }
        [Test] public void Brake_Overrides_Throttle_And_Bad_Input_Is_Safe()
        {
            var d = new DriverLogic(); Assert.AreEqual(0f, d.Compute(new DriverInput { Throttle = 1f, Brake = 1f }, 15f, 1f).TargetSpeedMps);
            foreach (var v in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 99f, -99f }) { var o = d.Compute(new DriverInput { Throttle = v, Brake = v, Steer = v }, v, 1f); Assert.IsFalse(float.IsNaN(o.TargetSpeedMps)); Assert.That(o.TargetSpeedMps, Is.InRange(0f, 50f)); Assert.That(o.Steer, Is.InRange(-1f, 1f)); }
        }
        [Test] public void Speeding_Is_Tracked_Only_When_Manned() { var d = new DriverLogic(); d.Compute(new DriverInput { Throttle = 1f }, 10f, 1f, 2f); Assert.AreEqual(20, d.SpeedingSeconds10); d.Compute(new DriverInput { Throttle = 1f }, 10f, 0.6f, 2f); Assert.AreEqual(20, d.SpeedingSeconds10); }
        [Test] public void Playable_Solo_And_At_All_Counts([Values(1, 2, 4, 8)] int players)
        {
            var reg = new StationRegistry { AllowDoubleHat = players == 1 }; var core = new StationCore(StationId.Driver, reg); Assert.IsTrue(core.SetOperator(new PlayerId(1)).IsOk); Assert.AreEqual(1f, core.Efficiency);
            core.SetOperator(PlayerId.None); Assert.AreEqual(0.6f, core.Efficiency, 1e-4f); Assert.Greater(new DriverLogic().Compute(new DriverInput(), 15f, core.Efficiency).TargetSpeedMps, 0f, "unmanned driver still drives");
        }
    }

    public class NavigatorLogicTests
    {
        [Test] public void CallOuts_Are_Sorted_Windowed_And_Shorter_When_Auto()
        {
            var n = new NavigatorLogic(); n.SetEvents(new[] { new CallOut { Key = "turn.left", DistanceMeters = 250 }, new CallOut { Key = "stop", DistanceMeters = 100 }, new CallOut { Key = "far", DistanceMeters = 900 }, new CallOut { Key = "nan", DistanceMeters = float.NaN } });
            var m = n.ActiveCallOuts(0f, 1f); Assert.AreEqual(2, m.Count); Assert.AreEqual("stop", m[0].Key); Assert.AreEqual(1, n.ActiveCallOuts(0f, 0.6f).Count); Assert.AreEqual(0, n.ActiveCallOuts(300f, 1f).Count);
        }
        [Test] public void Detour_Manned_Picks_Best_Auto_Takes_Default()
        {
            var n = new NavigatorLogic(); var o = new List<DetourOption> { new DetourOption { Id = "main", ExtraSeconds = 0, Risk01 = 0.3f, Reward01 = 0.1f }, new DetourOption { Id = "shortcut", ExtraSeconds = 10, Risk01 = 0.1f, Reward01 = 0.5f } };
            Assert.AreEqual(1, n.Choose(o, 1f).Value); Assert.AreEqual(0, n.Choose(o, 0.6f).Value); Assert.AreEqual(ErrorCode.InvalidArgument, n.Choose(null, 1f).Code); Assert.AreEqual(ErrorCode.InvalidArgument, n.Choose(new List<DetourOption>(), 1f).Code);
        }
    }

    public class ConductorLogicTests
    {
        static FareTicket T(int id, int fare = 2, bool pass = false, bool disp = false) => new FareTicket { PassengerId = id, Fare = fare, HasPass = pass, Disputes = disp };
        [Test] public void Pass_Holders_Board_First_Then_FIFO_And_Fares_Sum()
        {
            var c = new ConductorLogic(); c.Enqueue(T(1)); c.Enqueue(T(2, pass: true)); c.Enqueue(T(3));
            Assert.AreEqual(0, c.ServeNext().Value); Assert.AreEqual(2, c.ServeNext().Value); Assert.AreEqual(2, c.ServeNext().Value); Assert.AreEqual(4, c.Collected); Assert.AreEqual(ErrorCode.InvalidState, c.ServeNext().Code);
        }
        [Test] public void Dispute_Blocks_Then_Resolves_Or_Escalates()
        {
            var c = new ConductorLogic(); c.Enqueue(T(1, disp: true)); c.Enqueue(T(2)); Assert.AreEqual(ErrorCode.Denied, c.ServeNext().Code); Assert.AreEqual(2, c.Next().PassengerId, "others are served while a dispute is open");
            Assert.IsTrue(c.Resolve(1, true).IsOk); Assert.AreEqual(2, c.Collected); Assert.AreEqual(ErrorCode.NotFound, c.Resolve(1, true).Code);
            var d = new ConductorLogic(); d.Enqueue(T(5, disp: true)); d.ServeNext(); var esc = new List<int>(); for (int i = 0; i < 100; i++) d.Update(0.1f, 0.6f, esc.Add); Assert.AreEqual(1, esc.Count); Assert.AreEqual(1, d.Escalations);
        }
        [Test] public void Manned_Has_Longer_Dispute_Patience_And_Validation()
        {
            var c = new ConductorLogic(); c.Enqueue(T(1, disp: true)); c.ServeNext(); for (int i = 0; i < 100; i++) c.Update(0.1f, 1f); Assert.AreEqual(0, c.Escalations, "10 s < 20 s manned"); for (int i = 0; i < 120; i++) c.Update(0.1f, 1f); Assert.AreEqual(1, c.Escalations);
            Assert.AreEqual(ErrorCode.InvalidArgument, c.Enqueue(null).Code); Assert.AreEqual(ErrorCode.InvalidArgument, c.Enqueue(T(9, -1)).Code); c.Enqueue(T(9)); Assert.AreEqual(ErrorCode.Duplicate, c.Enqueue(T(9)).Code);
        }
    }

    public class DoorLogicTests
    {
        static void Run(DoorLogic d, float s, bool ob = false, float eff = 1f) { for (int i = 0; i < (int)(s * 10); i++) d.Update(0.1f, ob, eff); }
        [Test] public void Cannot_Open_While_Moving_And_Cycle_Works()
        {
            var d = new DoorLogic(); Assert.AreEqual(ErrorCode.Denied, d.Open(5f).Code); Assert.AreEqual(ErrorCode.Denied, d.Open(float.NaN).Code); Assert.IsTrue(d.Open(0f).IsOk); Run(d, 2f); Assert.AreEqual(DoorState.Open, d.State); Assert.IsTrue(d.Close().IsOk); Run(d, 2f); Assert.AreEqual(DoorState.Closed, d.State);
        }
        [Test] public void Obstruction_Jams_And_Manned_Unjams_Faster()
        {
            var m = new DoorLogic(); m.Open(0); Run(m, 2); m.Close(); Run(m, 0.5f, true); Assert.AreEqual(DoorState.Jammed, m.State); Assert.AreEqual(ErrorCode.InvalidState, m.Close().Code); Run(m, 2.2f); Assert.AreEqual(DoorState.Open, m.State);
            var a = new DoorLogic(); a.Open(0); Run(a, 2); a.Close(); Run(a, 0.5f, true, 0.6f); Run(a, 2.2f, false, 0.6f); Assert.AreEqual(DoorState.Jammed, a.State); Run(a, 3f, false, 0.6f); Assert.AreEqual(DoorState.Open, a.State); Assert.AreEqual(1, a.JamCount);
        }
        [Test] public void Ramp_Rules_And_Safety_Close()
        {
            var d = new DoorLogic(); Assert.AreEqual(ErrorCode.InvalidState, d.SetRamp(true, 0f).Code); d.Open(0); Run(d, 2); Assert.IsTrue(d.SetRamp(true, 0f).IsOk); Assert.AreEqual(ErrorCode.Denied, d.Close().Code); Assert.IsTrue(d.SetRamp(false, 0f).IsOk);
            d.SetRamp(true, 0f); Assert.IsTrue(d.SafetyClose(8f)); Assert.IsFalse(d.RampDeployed); Assert.AreEqual(DoorState.Closing, d.State); Assert.IsFalse(new DoorLogic().SafetyClose(8f));
        }
    }

    public class MechanicLogicTests
    {
        [Test] public void Driving_Hard_Overheats_Derates_And_Fuse_Blows_Repairable()
        {
            var m = new MechanicLogic(); for (int i = 0; i < 3000 && !m.FuseBlown; i++) m.Update(0.1f, 30f, 1f, 0.6f); Assert.IsTrue(m.Overheating); Assert.IsTrue(m.FuseBlown); Assert.AreEqual(0.25f, m.PowerFactor, 1e-4f);
            Assert.AreEqual(ErrorCode.InvalidState, new MechanicLogic().ReplaceFuse().Code); Assert.IsTrue(m.ReplaceFuse().IsOk); m.Cool(80f); Assert.AreEqual(1f, m.PowerFactor);
        }
        [Test] public void Fuel_Tyres_And_Stationary_Only_Repairs()
        {
            var m = new MechanicLogic(); for (int i = 0; i < 40000 && !m.OutOfFuel; i++) m.Update(0.1f, 0f, 0.5f, 1f); Assert.IsTrue(m.OutOfFuel); Assert.AreEqual(0f, m.PowerFactor);
            Assert.AreEqual(ErrorCode.Denied, m.Refuel(50, 5f).Code); Assert.AreEqual(ErrorCode.InvalidArgument, m.Refuel(0, 0f).Code); Assert.IsTrue(m.Refuel(50, 0f).IsOk); Assert.AreEqual(50f, m.Fuel, 1e-3f);
            var t = new MechanicLogic(); for (int i = 0; i < 100000 && !t.TyreFlat; i++) t.Update(0.1f, 30f, 0f, 1f); Assert.IsTrue(t.TyreFlat); Assert.AreEqual(0f, t.PowerFactor); Assert.AreEqual(ErrorCode.Denied, t.ReplaceTyre(3f).Code); Assert.IsTrue(t.ReplaceTyre(0f).IsOk); Assert.AreEqual(100f, t.TyreHealth);
        }
        [Test] public void Numeric_Edge_Cases() { var m = new MechanicLogic(); m.Update(1f, float.NaN, float.NaN, 1f); m.Update(1f, float.PositiveInfinity, 5f, 1f); m.Update(-1f, 1f, 1f, 1f); Assert.IsFalse(float.IsNaN(m.Heat)); Assert.IsFalse(float.IsNaN(m.TyreHealth)); Assert.IsTrue(m.Heat <= MechanicLogic.HeatMax); }
    }

    public class RoofLogicTests
    {
        [Test] public void Rack_Capacity_Mass_And_Validation()
        {
            var r = new RoofLogic(); for (int i = 0; i < 8; i++) Assert.IsTrue(r.Load(new Luggage { Id = i, MassKg = 10, HeightM = 0.4f }).IsOk); Assert.AreEqual(ErrorCode.QuotaExceeded, r.Load(new Luggage { Id = 9, MassKg = 1, HeightM = 1 }).Code);
            var h = new RoofLogic(); Assert.AreEqual(ErrorCode.Denied, h.Load(new Luggage { Id = 1, MassKg = 300, HeightM = 1 }).Code); Assert.AreEqual(ErrorCode.InvalidArgument, h.Load(new Luggage { Id = 1, MassKg = 0, HeightM = 1 }).Code); h.Load(new Luggage { Id = 1, MassKg = 5, HeightM = 1 }); Assert.AreEqual(ErrorCode.Duplicate, h.Load(new Luggage { Id = 1, MassKg = 5, HeightM = 1 }).Code);
        }
        [Test] public void Lurch_Throws_Unstrapped_Luggage_Strapped_Survives_Moderate()
        {
            var r = new RoofLogic(); r.Load(new Luggage { Id = 1, MassKg = 10, HeightM = 0.5f }); r.Load(new Luggage { Id = 2, MassKg = 10, HeightM = 0.5f }); Assert.IsTrue(r.Strap(2).IsOk); Assert.AreEqual(ErrorCode.NotFound, r.Strap(99).Code);
            var lost = r.ApplyAcceleration(5f, 0.6f); Assert.AreEqual(1, lost.Count); Assert.AreEqual(1, lost[0]); Assert.AreEqual(1, r.Items.Count); Assert.AreEqual(0, r.ApplyAcceleration(float.NaN, 1f).Count); Assert.AreEqual(1, r.ApplyAcceleration(20f, 1f).Count); Assert.AreEqual(2, r.Lost);
        }
        [Test] public void Overhead_Hazard_Clips_Tall_Luggage() { var r = new RoofLogic(); r.Load(new Luggage { Id = 1, MassKg = 5, HeightM = 1.2f }); r.Load(new Luggage { Id = 2, MassKg = 5, HeightM = 0.4f }); var hit = r.ApplyHazard(0.8f); Assert.AreEqual(1, hit.Count); Assert.AreEqual(1, hit[0]); Assert.AreEqual(1, r.Items.Count); }
    }

    public class EntertainerLogicTests
    {
        [Test] public void Genre_Match_Raises_Mood_Mismatch_Lowers_Off_Is_Neutral()
        {
            var e = new EntertainerLogic(); Assert.AreEqual(0f, e.MoodPerSecond(1, 100f, 1f)); e.SetMode(EntertainerMode.Radio, 2); Assert.Greater(e.MoodPerSecond(2, 100f, 1f), 0f); Assert.Less(e.MoodPerSecond(3, 100f, 1f), 0f); Assert.Less(e.MoodPerSecond(2, 100f, 0.6f), e.MoodPerSecond(2, 100f, 1f));
        }
        [Test] public void Karaoke_Is_Loud_And_Annoys_Noise_Sensitive() { var e = new EntertainerLogic(); e.SetMode(EntertainerMode.Karaoke, 1); Assert.Greater(e.NoiseLevel, 70f); Assert.Less(e.MoodPerSecond(1, 40f, 1f), 0f); Assert.Greater(e.MoodPerSecond(1, 90f, 1f), 0f); }
        [Test] public void PA_Cooldown_And_Validation()
        {
            var e = new EntertainerLogic(); Assert.IsTrue(e.SetMode(EntertainerMode.PA).IsOk); e.Update(1f); Assert.AreEqual(EntertainerMode.PA, e.Mode); Assert.AreEqual(ErrorCode.Denied, e.SetMode(EntertainerMode.PA).Code); e.Update(20f); Assert.AreEqual(EntertainerMode.Off, e.Mode); Assert.IsTrue(e.SetMode(EntertainerMode.PA).IsOk); Assert.AreEqual(ErrorCode.InvalidArgument, e.SetMode(EntertainerMode.Radio, 9).Code);
        }
    }

    public class SupervisorLogicTests
    {
        [Test] public void Rulings_Use_Stamps_And_Track_Accuracy()
        {
            var s = new SupervisorLogic(); Assert.IsTrue(s.Rule(new Violation { CardId = "c", Genuine = true }, true).IsOk); Assert.IsTrue(s.Rule(new Violation { CardId = "c", Genuine = false }, true).IsOk); Assert.AreEqual(0.5f, s.Accuracy); Assert.AreEqual(3, s.StampsLeft);
            s.Rule(new Violation { CardId = "c" }, false); s.Rule(new Violation { CardId = "c" }, false); s.Rule(new Violation { CardId = "c" }, false); Assert.AreEqual(ErrorCode.QuotaExceeded, s.Rule(new Violation { CardId = "c" }, false).Code); s.NewStop(); Assert.AreEqual(5, s.StampsLeft); Assert.AreEqual(ErrorCode.InvalidArgument, s.Rule(new Violation(), true).Code);
        }
        [Test] public void Rest_Call_Resets_Fatigue_With_Cooldown()
        {
            var s = new SupervisorLogic(); var p = new PlayerId(7); s.TickFatigue(p, 150f); Assert.AreEqual(0.5f, s.Fatigue(p), 1e-4f); Assert.IsTrue(s.CallRest(p).IsOk); Assert.AreEqual(0f, s.Fatigue(p)); Assert.AreEqual(ErrorCode.Denied, s.CallRest(p).Code); s.Update(61f); Assert.IsTrue(s.CallRest(p).IsOk); Assert.AreEqual(ErrorCode.InvalidArgument, s.CallRest(PlayerId.None).Code); s.TickFatigue(PlayerId.None, 5f);
        }
    }
}