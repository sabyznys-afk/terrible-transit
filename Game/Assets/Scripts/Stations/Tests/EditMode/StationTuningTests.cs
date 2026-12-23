using System;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations.Tests
{
    /// <summary>C06: the tuning table reproduces today's behaviour at its defaults, overrides really change the logic, and the defects fixed in C06 stay fixed.</summary>
    public class StationTuningTests
    {
        [SetUp] public void Up() => StationTuning.Reset();
        [TearDown] public void Down() => StationTuning.Reset();

        [Test] public void Defaults_Equal_The_Legacy_Public_Constants()
        {
            var t = new StationTuning();
            Assert.AreEqual(NavigatorLogic.ManualLookAheadM, t.ManualLookAheadM); Assert.AreEqual(NavigatorLogic.AutoLookAheadM, t.AutoLookAheadM);
            Assert.AreEqual(ConductorLogic.DisputeTimeoutManned, t.DisputeTimeoutManned); Assert.AreEqual(ConductorLogic.DisputeTimeoutAuto, t.DisputeTimeoutAuto);
            Assert.AreEqual(DoorLogic.MoveSeconds, t.DoorMoveSeconds); Assert.AreEqual(DoorLogic.MaxOpenSpeedMps, t.DoorMaxOpenSpeedMps); Assert.AreEqual(DoorLogic.UnjamManned, t.UnjamManned); Assert.AreEqual(DoorLogic.UnjamAuto, t.UnjamAuto);
            Assert.AreEqual(MechanicLogic.OverheatAt, t.OverheatAt); Assert.AreEqual(MechanicLogic.TyreWearPerKm, t.TyreWearPerKm);
            Assert.AreEqual(RoofLogic.SlideThresholdMps2, t.SlideThresholdMps2); Assert.AreEqual(RoofLogic.StrappedThresholdMps2, t.StrappedThresholdMps2);
            Assert.AreEqual(EntertainerLogic.PaAnnounceSec, t.PaAnnounceSec); Assert.AreEqual(EntertainerLogic.PaCooldownSec, t.PaCooldownSec); Assert.AreEqual(EntertainerLogic.KaraokeNoise, t.KaraokeNoise); Assert.AreEqual(EntertainerLogic.RadioNoise, t.RadioNoise);
            Assert.AreEqual(SupervisorLogic.StampsPerStop, t.StampsPerStop); Assert.AreEqual(SupervisorLogic.RestCooldownSec, t.RestCooldownSec);
            Assert.AreEqual(AssignmentPlanner.SwapCooldownSeconds, t.SwapCooldownSeconds); Assert.AreEqual(AssignmentPlanner.HotSeatWindowSeconds, t.HotSeatWindowSeconds);
            Assert.AreEqual(AssignmentPlanner.StampsPerSeatChange, t.StampsPerSeatChange); Assert.AreEqual(AssignmentPlanner.StampsCompletionBonus, t.StampsCompletionBonus);
        }

        [Test] public void Defaults_Equal_The_Literal_Values_Of_Before_C06()
        {
            var t = new StationTuning();   // literals copied from the pre-C06 source: this is the "nothing changes" pin
            Assert.AreEqual(300f, t.ManualLookAheadM); Assert.AreEqual(120f, t.AutoLookAheadM); Assert.AreEqual(120f, t.DetourSecondsPerPoint);
            Assert.AreEqual(20f, t.DisputeTimeoutManned); Assert.AreEqual(8f, t.DisputeTimeoutAuto);
            Assert.AreEqual(1.5f, t.DoorMoveSeconds); Assert.AreEqual(1f, t.DoorMaxOpenSpeedMps); Assert.AreEqual(2f, t.UnjamManned); Assert.AreEqual(5f, t.UnjamAuto); Assert.AreEqual(5f, t.DoorSafetyCloseSpeedMps);
            Assert.AreEqual(100f, t.OverheatAt); Assert.AreEqual(4f, t.TyreWearPerKm); Assert.AreEqual(2.5f, t.HeatPerLoad); Assert.AreEqual(0.02f, t.HeatPerMps); Assert.AreEqual(1.2f, t.HeatPassiveCool); Assert.AreEqual(0.4f, t.HeatMannedCool);
            Assert.AreEqual(0.05f, t.FuelIdleBurnPerSec); Assert.AreEqual(0.15f, t.FuelThrottleBurnPerSec); Assert.AreEqual(0.5f, t.ServiceMaxSpeedMps); Assert.AreEqual(0.9f, t.FuseBlowThrottle); Assert.AreEqual(10f, t.FuseBlowHeatMargin);
            Assert.AreEqual(1.5f, t.OverRevHeatPerSec); Assert.AreEqual(2f, t.ClutchSlipHeatPerSec); Assert.AreEqual(0.5f, t.FusePowerFactor); Assert.AreEqual(0.5f, t.OverheatPowerFactor);
            Assert.AreEqual(3f, t.SlideThresholdMps2); Assert.AreEqual(9f, t.StrappedThresholdMps2); Assert.AreEqual(0.8f, t.MannedForceFactor);
            Assert.AreEqual(5f, t.PaAnnounceSec); Assert.AreEqual(15f, t.PaCooldownSec); Assert.AreEqual(75f, t.KaraokeNoise); Assert.AreEqual(45f, t.RadioNoise); Assert.AreEqual(60f, t.PaNoise); Assert.AreEqual(10f, t.IdleNoise);
            Assert.AreEqual(0.04f, t.RadioMatchMood); Assert.AreEqual(-0.01f, t.RadioMissMood); Assert.AreEqual(0.06f, t.KaraokeMatchMood); Assert.AreEqual(-0.03f, t.KaraokeMissMood); Assert.AreEqual(0.02f, t.PaMood); Assert.AreEqual(-0.1f, t.NoisePenaltyMood);
            Assert.AreEqual(5, t.StampsPerStop); Assert.AreEqual(60f, t.RestCooldownSec); Assert.AreEqual(300f, t.FatigueFullSec);
            Assert.AreEqual(30.0, t.SwapCooldownSeconds); Assert.AreEqual(60.0, t.HotSeatWindowSeconds); Assert.AreEqual(2, t.StampsPerSeatChange); Assert.AreEqual(5, t.StampsCompletionBonus);
            Assert.AreEqual(0.9f, t.NearLimitFraction); Assert.AreEqual(1f, t.OverLimitToleranceKph);
            Assert.AreEqual(8f, t.AutoStrapSec); Assert.AreEqual(20f, t.ComplaintSec); Assert.AreEqual(0.4f, t.UpheldCheer); Assert.AreEqual(0.3f, t.WrongRulingUpset); Assert.AreEqual(10f, t.AutoRepairSec); Assert.AreEqual(20f, t.AutoDamageRepairSec); Assert.AreEqual(0.1f, t.PaMoodBoost); Assert.AreEqual(0.1f, t.HudRefreshSeconds);
        }

        [Test] public void Mechanic_Defaults_Match_The_Original_Formulas_Exactly()
        {
            var m = new MechanicLogic(); float heat = 60f, fuel = 100f, tyre = 100f; bool fuse = false;
            for (int i = 0; i < 4000; i++)
            {
                float dt = 0.05f, sp = 5f + (i % 40), th = (i % 7) / 6f, eff = i % 3 == 0 ? 0.6f : 1f, load = (i % 5) / 4f; bool over = i % 11 == 0; float slip = (i % 13) / 12f;
                m.Update(dt, sp, th, eff, load, over, slip);
                float extra = (over ? 1.5f : 0f) + Num.Clamp01(slip) * 2f;                                    // reference implementation = the code before C06
                heat = Num.Clamp(heat + dt * (load * 2.5f + sp * 0.02f - 1.2f - (eff >= 0.999f ? 0.4f : 0f) + extra), 20f, 120f);
                fuel = Math.Max(0f, fuel - dt * (0.05f + th * 0.15f)); tyre = Math.Max(0f, tyre - dt * sp / 1000f * 4f);
                if (th > 0.9f && heat > 110f) fuse = true;
                Assert.AreEqual(heat, m.Heat, 0f, "heat step " + i); Assert.AreEqual(fuel, m.Fuel, 0f); Assert.AreEqual(tyre, m.TyreHealth, 0f); Assert.AreEqual(fuse, m.FuseBlown);
            }
        }

        [Test] public void Door_Defaults_Keep_Timings()
        {
            var d = new DoorLogic(); d.Open(0f); d.Update(1.49f, false, 1f); Assert.AreEqual(DoorState.Opening, d.State); d.Update(0.02f, false, 1f); Assert.AreEqual(DoorState.Open, d.State);
            d.Close(); d.Update(1.5f, true, 1f); Assert.AreEqual(DoorState.Jammed, d.State); Assert.AreEqual(2f, d.JamTimer);
            var a = new DoorLogic(); a.Open(0f); a.Update(1.5f, false, 0.6f); a.Close(); a.Update(0.1f, true, 0.6f); Assert.AreEqual(5f, a.JamTimer);
            Assert.IsTrue(new DoorLogic().Open(1f).IsOk); Assert.AreEqual(ErrorCode.Denied, new DoorLogic().Open(1.01f).Code);
            var s = new DoorLogic(); s.Open(0f); s.Update(2f, false, 1f); Assert.IsFalse(s.SafetyClose(5f)); Assert.IsTrue(s.SafetyClose(5.01f));
        }

        [Test] public void Conductor_Entertainer_Supervisor_Roof_Defaults_Keep_Behaviour()
        {
            foreach (var pair in new[] { (1f, 20f), (0.6f, 8f) })
            {
                var c = new ConductorLogic(); c.Enqueue(new FareTicket { PassengerId = 1, Fare = 2, Disputes = true }); c.ServeNext(); int esc = 0;
                c.Update(pair.Item2 - 0.01f, pair.Item1, _ => esc++); Assert.AreEqual(0, esc); c.Update(0.02f, pair.Item1, _ => esc++); Assert.AreEqual(1, esc);
            }
            var e = new EntertainerLogic(); e.SetMode(EntertainerMode.Radio, 2); Assert.AreEqual(0.04f, e.MoodPerSecond(2, 99f, 1f), 1e-6f); Assert.AreEqual(-0.01f, e.MoodPerSecond(1, 99f, 1f), 1e-6f); Assert.AreEqual(0.04f - 0.1f, e.MoodPerSecond(2, 40f, 1f), 1e-6f);
            e.SetMode(EntertainerMode.Karaoke, 2); Assert.AreEqual(75f, e.NoiseLevel); Assert.AreEqual(0.06f, e.MoodPerSecond(2, 99f, 1f), 1e-6f); Assert.AreEqual(-0.03f, e.MoodPerSecond(0, 99f, 1f), 1e-6f);
            e.SetMode(EntertainerMode.PA); Assert.AreEqual(60f, e.NoiseLevel); Assert.AreEqual(0.02f, e.MoodPerSecond(0, 99f, 1f), 1e-6f); e.Update(4.9f); Assert.AreEqual(EntertainerMode.PA, e.Mode); e.Update(0.2f); Assert.AreEqual(EntertainerMode.Off, e.Mode); Assert.AreEqual(10f, e.NoiseLevel);
            Assert.AreEqual(ErrorCode.Denied, e.SetMode(EntertainerMode.PA).Code); e.Update(10f); Assert.IsTrue(e.SetMode(EntertainerMode.PA).IsOk);
            var s = new SupervisorLogic(); Assert.AreEqual(5, s.StampsLeft); var p = new PlayerId(1); s.TickFatigue(p, 150f); Assert.AreEqual(0.5f, s.Fatigue(p), 1e-6f); Assert.IsTrue(s.CallRest(p).IsOk); s.Update(59.9f); Assert.AreEqual(ErrorCode.Denied, s.CallRest(p).Code); s.Update(0.2f); Assert.IsTrue(s.CallRest(p).IsOk);
            var r = new RoofLogic(); r.Load(new Luggage { Id = 1, MassKg = 5, HeightM = 0.3f }); r.Load(new Luggage { Id = 2, MassKg = 5, HeightM = 0.3f, Strapped = true });
            Assert.AreEqual(0, r.ApplyAcceleration(3.7f, 1f).Count, "3.7 * 0.8 = 2.96 stays below 3"); Assert.AreEqual(1, r.ApplyAcceleration(3.8f, 1f).Count, "3.8 * 0.8 = 3.04 slides the unstrapped one"); Assert.AreEqual(1, r.ApplyAcceleration(9.01f, 0.6f).Count);
            var n = new NavigatorLogic(); n.SetEvents(new[] { new CallOut { Key = "a", DistanceMeters = 299f }, new CallOut { Key = "b", DistanceMeters = 301f } });
            Assert.AreEqual(1, n.ActiveCallOuts(0f, 1f).Count); Assert.AreEqual(0, n.ActiveCallOuts(0f, 0.6f).Count);
        }

        [Test] public void Planner_Defaults_Keep_Swap_And_HotSeat_Numbers()
        {
            var a = new AssignmentPlanner(); a.SetCrew(new[] { new PlayerId(1), new PlayerId(2) });
            Assert.IsTrue(a.Swap(new PlayerId(1), new PlayerId(2), 100.0).IsOk); Assert.AreEqual(30.0, a.SwapCooldownLeft(new PlayerId(1), 100.0), 1e-9); Assert.AreEqual(ErrorCode.RateLimited, a.Swap(new PlayerId(1), new PlayerId(2), 129.9).Code);
            Assert.IsTrue(a.StartHotSeat(200.0).IsOk); Assert.AreEqual(60.0, a.HotSeatTimeLeft(200.0), 1e-9);
            Assert.IsTrue(a.Swap(new PlayerId(1), new PlayerId(2), 201.0).IsOk); var aw = a.TakeAwards(); Assert.AreEqual(2 * 2 + 2 * 5, System.Linq.Enumerable.Sum(aw, x => x.Stamps));
        }

        // ---------------------------------------------------------------- overrides really change the logic
        [Test] public void Overrides_Change_Door_Timing_And_Reset_Restores_It()
        {
            var t = new StationTuning { DoorMoveSeconds = 3f }; StationTuning.Active = t;
            var d = new DoorLogic(); d.Open(0f); d.Update(2f, false, 1f); Assert.AreEqual(DoorState.Opening, d.State); d.Update(1.1f, false, 1f); Assert.AreEqual(DoorState.Open, d.State);
            StationTuning.Reset(); var e = new DoorLogic(); e.Open(0f); e.Update(1.5f, false, 1f); Assert.AreEqual(DoorState.Open, e.State);
        }

        [Test] public void Overrides_Change_Mechanic_Conductor_Entertainer_Planner_Roof()
        {
            var t = new StationTuning { FuelIdleBurnPerSec = 1f, DisputeTimeoutManned = 5f, PaCooldownSec = 30f, SwapCooldownSeconds = 5.0, ServiceMaxSpeedMps = 3f, MannedForceFactor = 1f, StampsPerStop = 2, OverheatAt = 70f };
            StationTuning.Active = t;
            var m = new MechanicLogic(); m.Update(10f, 0f, 0f, 1f); Assert.AreEqual(90f, m.Fuel, 1e-3f); Assert.IsTrue(m.Overheating == (m.Heat >= 70f)); m.Refuel(5f, 2.5f); Assert.IsTrue(m.Refuel(5f, 2.5f).IsOk);
            var c = new ConductorLogic(); c.Enqueue(new FareTicket { PassengerId = 1, Fare = 2, Disputes = true }); c.ServeNext(); int esc = 0; c.Update(5f, 1f, _ => esc++); Assert.AreEqual(1, esc);
            var e = new EntertainerLogic(); e.SetMode(EntertainerMode.PA); Assert.AreEqual(30f, e.PaCooldown);
            var a = new AssignmentPlanner(); a.SetCrew(new[] { new PlayerId(1), new PlayerId(2) }); a.Swap(new PlayerId(1), new PlayerId(2), 0.0); Assert.AreEqual(5.0, a.SwapCooldownLeft(new PlayerId(1), 0.0), 1e-9); Assert.IsTrue(a.Swap(new PlayerId(1), new PlayerId(2), 5.0).IsOk);
            var r = new RoofLogic(); r.Load(new Luggage { Id = 1, MassKg = 5, HeightM = 0.3f }); Assert.AreEqual(1, r.ApplyAcceleration(3.1f, 1f).Count);
            Assert.AreEqual(2, new SupervisorLogic().StampsLeft);
        }

        [Test] public void Active_Is_Never_Null_And_Clone_Is_Independent()
        {
            StationTuning.Active = null; Assert.IsNotNull(StationTuning.Active); var c = StationTuning.Active.Clone(); c.DoorMoveSeconds = 9f; Assert.AreEqual(1.5f, StationTuning.Active.DoorMoveSeconds);
        }

        // ---------------------------------------------------------------- C06 defects
        [Test] public void Service_Actions_Refuse_Nan_And_Reversing_Speed()
        {
            var m = new MechanicLogic(); m.Update(100f, 0f, 0f, 1f);
            foreach (var v in new[] { float.NaN, -3f, 3f, float.PositiveInfinity, float.NegativeInfinity })
            {
                Assert.AreEqual(ErrorCode.Denied, m.Refuel(10f, v).Code, "refuel at " + v); Assert.AreEqual(ErrorCode.Denied, m.ReplaceTyre(v).Code, "tyre at " + v);
            }
            Assert.IsTrue(m.Refuel(10f, -0.4f).IsOk, "creeping back at 0.4 m/s is still stopped"); Assert.IsTrue(m.ReplaceTyre(0f).IsOk);
        }

        [Test] public void A_Stuck_Door_Does_Not_Change_State_On_Safety_Close()
        {
            var d = new DoorLogic(); d.Open(0f); d.Update(2f, false, 1f); d.Stuck = true;
            Assert.IsFalse(d.SafetyClose(20f)); Assert.AreEqual(DoorState.Open, d.State); d.Stuck = false; Assert.IsTrue(d.SafetyClose(20f)); Assert.AreEqual(DoorState.Closing, d.State);
        }
    }
}
