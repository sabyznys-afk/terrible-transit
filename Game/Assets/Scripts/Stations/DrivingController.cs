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
    /// Degraded is raised for HUD/diagnostics and the bus is brought to a stand, the autopilot only holding it on the road.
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
        /// <summary>Top speed Clunky Auto may ask for while nobody steers (the game stops a driverless bus with it). No cap by default.</summary>
        public float AutoCapMps { get; set; } = float.PositiveInfinity;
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
        /// <summary>Player option "manual gearbox" (lever mode: no clutch pedal, no grinding, stalls restart by themselves). Applies to a local driver only, see <see cref="ManualAllowed"/>.</summary>
        public bool ManualGearbox { get; private set; }
        /// <summary>False for a remote driver or a replica: they cannot send shift pulses, so the box is forced automatic (no network change). Set by the game each frame/hand-over.</summary>
        public bool ManualAllowed { get; set; } = true;
        /// <summary>A seated driver whose bus is held (doors open, parked): the box stays in the gear they chose.</summary>
        public bool KeepGear { get; set; }
        /// <summary>True while a manual box is actually in use (option on, allowed, and a player is steering).</summary>
        public bool IsManual => Drive.IsManual;
        public bool Shifting => Drive.Shifting;
        public int ShiftCount => Drive.ShiftCount;
        public int LastShiftDir => Drive.LastShiftDir;
        /// <summary>Raised after a real gear change in a manual box: (new gear, +1 up / -1 down). The tutorial and the shift sound listen to this.</summary>
        public event Action<int, int> Shifted;
        /// <summary>Slowdown while the drive is cut (stall, neutral, clutch out) so the bus coasts to a stop.</summary>
        public const float CoastDecelMps2 = 2.5f;
        /// <summary>A bus nobody is in command of is brought to a stand with this: gentle enough to keep riders on their feet.</summary>
        public const float HoldBrakeMps2 = 2f;
        /// <summary>Slowdown when the player only lifts off the throttle. The brake pedal asks for its share of the profile's brake, up to
        /// all of it: an emergency stop is something one does, not something that happens on lifting off (DR-0032).</summary>
        public const float LiftOffMps2 = 2f;
        /// <summary>Share of the engine's pull the lightest touch of the throttle gets; it grows with the pedal, and from
        /// <see cref="FullPullThrottle"/> on it is all of it.</summary>
        public const float LightThrottleShare = 0.3f, FullPullThrottle = 0.75f;
        /// <summary>A pedal that went down within this many seconds counts as being pressed.</summary>
        public const float PressHoldSec = 0.15f;

        /// <summary>Where the throttle was a moment ago: a pedal on its way down never slows the bus. A predicting client hands this
        /// back before it drives its steps again.</summary>
        public struct PedalState { public float Throttle, Pressing; }
        public PedalState Pedal { get; set; }

        bool PressingThrottle(float dt, float throttle)
        {
            var was = Pedal;
            float left = throttle > was.Throttle + 0.001f ? PressHoldSec : throttle < was.Throttle - 0.001f ? 0f : Math.Max(0f, was.Pressing - dt);
            Pedal = new PedalState { Throttle = throttle, Pressing = left };
            return left > 0f;
        }

        public DrivingController(BusRouteFollower bus, HandlingProfile profile)
        {
            Bus = bus ?? throw new ArgumentNullException(nameof(bus)); SetProfile(profile ?? throw new ArgumentNullException(nameof(profile)));
        }

        /// <summary>The gear selector (DR-0023). Works on a lever-mode box only; DemoGame switches the box over first.</summary>
        public GearChoice SelectGear(int gear) => !ManualGearbox || !ManualAllowed ? GearChoice.Unavailable : Drive.SelectGear(gear, Bus.SignedSpeedMps);

        /// <summary>Takes over the box of the bus being copied: 0 automatic, else its gear + 2.</summary>
        public void AdoptGearbox(int box)
        {
            ManualAllowed = box > 0; SetManual(box > 0);
            if (box > 0) { Drive.ForceAutomatic = false; Drive.Adopt(box - 2); }
        }

        public void SetProfile(HandlingProfile p) { if (p == null) throw new ArgumentNullException(nameof(p)); Profile = p; Bus.ApplyProfile(p); BuildDrive(0f); Bus.CoastDecelMps2 = CoastDecelMps2; }

        // the spec is a per-controller clone: the shared HandlingProfiles objects are never mutated
        void BuildDrive(float speedMps)
        {
            var spec = (Profile.Transmission ?? new TransmissionSpec()).Clone();
            if (ManualGearbox) spec.Mode = TransmissionMode.Manual;
            Drive = new DriveTrain(spec) { AutoClutch = ManualGearbox };
            if (ManualGearbox && speedMps >= 1f) Drive.ChangeMode(TransmissionMode.Manual, speedMps);
            _seenShifts = Drive.ShiftCount;
        }
        int _seenShifts;

        /// <summary>Turns lever-mode manual gearbox on or off for this controller. On: neutral at a standstill, otherwise the best-fit gear. Off: back to the profile's own mode (automatic, gear 1).</summary>
        public void SetManual(bool on)
        {
            if (ManualGearbox == on) return;
            ManualGearbox = on; BuildDrive(Bus.SpeedKph / 3.6f);
        }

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
            Drive.ForceAutomatic = (!PlayerSteering && !KeepGear) || !ManualAllowed;
            var inp = usable ? cmd.Input : default;
            if (PlayerSteering || !KeepGear) Drive.Update(dt, new DriveTrainInput { Throttle01 = Num.Clamp01(inp.Throttle), Brake01 = Num.Clamp01(inp.Brake), WheelSpeedMps = Bus.SpeedKph / 3.6f, ClutchPedal01 = Num.Clamp01(inp.Clutch), ShiftUp = inp.ShiftUp, ShiftDown = inp.ShiftDown });
            float throttle = Num.Clamp01(inp.Throttle), brake = Num.Clamp01(inp.Brake);
            // the throttle says how hard the player pulls away as well as how fast they mean to go; Clunky Auto pulls in full
            Bus.AccelScale = Drive.TorqueFactor * (PlayerSteering ? Math.Min(1f, LightThrottleShare + (1f - LightThrottleShare) * throttle / FullPullThrottle) : 1f);
            Bus.ExtraLocalAccelZ = Drive.Jolt;
            bool pressing = PressingThrottle(dt, throttle) && brake <= 0f;
            if (Drive.ShiftCount != _seenShifts) { _seenShifts = Drive.ShiftCount; if (Drive.IsManual) Shifted?.Invoke(Drive.Gear, Drive.LastShiftDir); }
            LastOutput = o; // somebody has the wheel but nothing usable comes from them (still loading, a lost connection): the bus never drives on for them
            // with a gearbox the bus backs up in R on the throttle; an automatic backs up on the held brake
            bool box = PlayerSteering && Drive.IsManual, backing = box && Drive.Gear < 0;
            float reverse = !PlayerSteering ? 0f
                : backing ? (inp.Brake > 0f || !(Power > 0f) ? 0f : Num.Clamp01(inp.Throttle))
                : box || inp.Throttle > 0f ? 0f : Num.Clamp01(inp.Brake);
            float auto = Degraded ? Math.Max(0f, Bus.SpeedKph / 3.6f - HoldBrakeMps2 * dt) : Math.Min(o.TargetSpeedMps, AutoCapMps);
            float target = (PlayerSteering ? (backing ? 0f : o.TargetSpeedMps) : auto) * Num.Clamp01(Power);
            // lifting off slows gently and the brake pedal adds to that in proportion, up to the profile's whole brake
            float slowing = pressing ? 0f : LiftOffMps2 + brake * Math.Max(0f, Bus.MaxBrakeMps2 - LiftOffMps2);
            // only forwards, and not with no drive at all: a broken-down bus stands as before
            if (PlayerSteering && !backing && Power > 0f && Bus.SignedSpeedMps > 0.01f)
                target = Math.Max(target, Bus.SignedSpeedMps - slowing * dt);
            Bus.TargetSpeedMps = target; Bus.AutoSteer = !PlayerSteering; Bus.SteerCommand = SteerBias == 0f ? o.Steer : Num.Clamp(o.Steer + SteerBias, -1f, 1f); Bus.ReverseInput = reverse; Bus.Step(dt);
        }
    }
}