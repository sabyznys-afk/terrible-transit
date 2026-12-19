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
        /// <summary>Pull added to the wheel input (-1..+1), e.g. a damaged tyre. 0 = none. Only felt while a player steers.</summary>
        public float SteerBias { get; set; }
        /// <summary>True when a usable manned command drove the last tick (the player steers); false = autopilot steers (Clunky Auto, unmanned, degraded).</summary>
        public bool PlayerSteering { get; private set; }
        /// <summary>Engine and gearbox of the active profile. Automatic by default: it then only reports gear/rpm and never changes the bus's acceleration.</summary>
        public DriveTrain Drive { get; private set; }
        public int Gear => Drive.Gear;
        public float Rpm => Drive.Rpm;
        public float Rpm01 => Drive.Rpm01;
        public bool Stalled => Drive.Stalled;
        /// <summary>Gearbox heat inputs for MechanicLogic.Update(dt, speed, throttle, eff, EngineLoad01, OverRev, ClutchSlip01).</summary>
        public float EngineLoad01 => Drive.EngineLoad01;
        public bool OverRev => Drive.OverRev;
        public float ClutchSlip01 => Drive.ClutchSlip01;
        /// <summary>Slowdown while the drive is cut (stall, neutral, clutch out) so the bus coasts to a stop.</summary>
        public const float CoastDecelMps2 = 2.5f;

        public DrivingController(BusRouteFollower bus, HandlingProfile profile)
        {
            Bus = bus ?? throw new ArgumentNullException(nameof(bus)); SetProfile(profile ?? throw new ArgumentNullException(nameof(profile)));
        }

        public void SetProfile(HandlingProfile p) { if (p == null) throw new ArgumentNullException(nameof(p)); Profile = p; Bus.ApplyProfile(p); Drive = new DriveTrain(p.Transmission ?? new TransmissionSpec()); Bus.CoastDecelMps2 = CoastDecelMps2; }

        /// <summary>
        /// Free driving: somebody sits at the wheel of a bus that could go and touches neither pedal. That is looking around, not
        /// being stuck, so the recovery watchdog's clock stands (see DemoGame.StandingByChoice). A bus that cannot go is not excused.
        /// </summary>
        public bool StandsByChoice(bool driverManned, bool brokenDown, DoorLogic door) =>
            Bus.FreeRoaming && PlayerSteering && driverManned
            && !brokenDown
            && door.State == DoorState.Closed && !door.Stuck && Bus.SpeedKph < 1f
            && LastOutput.TargetSpeedMps < 0.1f && !(Bus.ReverseInput > 0f);

        /// <summary>stationEfficiency: StationCore.Efficiency (1.0 manned, 0.6 unmanned).</summary>
        public void Tick(float dt, DriverCommand cmd, float speedLimitMps, float stationEfficiency)
        {
            if (!(dt > 0f)) return;
            bool usable = cmd.Valid && !(cmd.AgeSec > StaleAfterSec) && !float.IsNaN(cmd.AgeSec) && stationEfficiency >= 0.999f;
            Degraded = stationEfficiency >= 0.999f && !usable;
            float eff = usable ? stationEfficiency : StationRules.ClunkyAutoEfficiency;
            var o = Driver.Compute(usable ? cmd.Input : default, speedLimitMps, eff, dt);
            PlayerSteering = usable && eff >= 0.999f;
            // gearbox: an unmanned or degraded driver shifts automatically and never stalls
            Drive.ForceAutomatic = !PlayerSteering;
            var inp = usable ? cmd.Input : default;
            Drive.Update(dt, new DriveTrainInput { Throttle01 = Num.Clamp01(inp.Throttle), Brake01 = Num.Clamp01(inp.Brake), WheelSpeedMps = Bus.SpeedKph / 3.6f, ClutchPedal01 = Num.Clamp01(inp.Clutch), ShiftUp = inp.ShiftUp, ShiftDown = inp.ShiftDown });
            Bus.AccelScale = Drive.TorqueFactor; Bus.ExtraLocalAccelZ = Drive.Jolt;
            LastOutput = o; Bus.TargetSpeedMps = o.TargetSpeedMps * Num.Clamp01(Power); Bus.AutoSteer = !PlayerSteering; Bus.SteerCommand = SteerBias == 0f ? o.Steer : Num.Clamp(o.Steer + SteerBias, -1f, 1f); Bus.ReverseInput = PlayerSteering && !(inp.Throttle > 0f) ? Num.Clamp01(inp.Brake) : 0f; Bus.Step(dt);
        }
    }
}