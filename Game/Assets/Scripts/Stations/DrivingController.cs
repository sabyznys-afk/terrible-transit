using System;
using TerribleTransit.Contracts;
using TerribleTransit.Sim;

namespace TerribleTransit.Stations
{
    /// <summary>One tick of driver input as received from the host (the network layer fills Age when the packet is late).</summary>
    public struct DriverCommand { public DriverInput Input; public float AgeSec; public bool Valid; }

    /// <summary>
    /// C10: binds the Driver station to the bus. DriverLogic decides (speed + steer), BusRouteFollower (the only vehicle controller)
    /// executes through the active HandlingProfile. Missing, invalid or stale (older than StaleAfterSec) commands never reach the bus:
    /// the station degrades to Clunky Auto (60 percent cruise, no steering) and Degraded is raised for HUD/diagnostics.
    /// </summary>
    public sealed class DrivingController
    {
        public const float StaleAfterSec = 0.5f;
        public BusRouteFollower Bus { get; }
        public DriverLogic Driver { get; } = new DriverLogic();
        public HandlingProfile Profile { get; private set; }
        public bool Degraded { get; private set; }
        /// <summary>0..1 share of the requested speed the vehicle can deliver (mechanical faults).</summary>
        public float Power { get; set; } = 1f;
        public DriverOutput LastOutput { get; private set; }

        public DrivingController(BusRouteFollower bus, HandlingProfile profile)
        {
            Bus = bus ?? throw new ArgumentNullException(nameof(bus)); SetProfile(profile ?? throw new ArgumentNullException(nameof(profile)));
        }

        public void SetProfile(HandlingProfile p) { if (p == null) throw new ArgumentNullException(nameof(p)); Profile = p; Bus.ApplyProfile(p); }

        /// <summary>stationEfficiency: StationCore.Efficiency (1.0 manned, 0.6 unmanned).</summary>
        public void Tick(float dt, DriverCommand cmd, float speedLimitMps, float stationEfficiency)
        {
            if (!(dt > 0f)) return;
            bool usable = cmd.Valid && !(cmd.AgeSec > StaleAfterSec) && !float.IsNaN(cmd.AgeSec) && stationEfficiency >= 0.999f;
            Degraded = stationEfficiency >= 0.999f && !usable;
            float eff = usable ? stationEfficiency : StationRules.ClunkyAutoEfficiency;
            var o = Driver.Compute(usable ? cmd.Input : default, speedLimitMps, eff, dt);
            LastOutput = o; Bus.TargetSpeedMps = o.TargetSpeedMps * Num.Clamp01(Power); Bus.SteerCommand = o.Steer; Bus.Step(dt);
        }
    }
}