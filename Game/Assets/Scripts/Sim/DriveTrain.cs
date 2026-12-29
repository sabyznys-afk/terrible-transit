using System;

namespace TerribleTransit.Sim
{
    public enum TransmissionMode { Automatic, Manual }

    /// <summary>What became of picking a gear on the selector (DR-0023). Anything but Selected and Same leaves the box as it was.</summary>
    public enum GearChoice { Selected, Same, Busy, TooFast, TooSlow, Moving, Unavailable }

    /// <summary>
    /// Mechanical description of one bus type's drivetrain (data only, see Documentation/GEARBOX.md). Lives on <see cref="HandlingProfile.Transmission"/>.
    /// Every bus ships as Automatic; flipping Mode to Manual is the only switch needed to get clutch, stall and shift inputs.
    /// All numbers are PLACEHOLDERS (assumed, not measured) for tuning in playtests.
    /// </summary>
    public sealed class TransmissionSpec
    {
        public TransmissionMode Mode = TransmissionMode.Automatic;
        /// <summary>Forward gear ratios, gear 1 first (highest ratio). Final drive is separate. Reverse uses the first ratio.</summary>
        public float[] GearRatios = { 5.5f, 3.5f, 2.2f, 1.7f, 1.38f };
        public float FinalDrive = 4.1f;
        public float WheelRadiusM = 0.5f;
        public float IdleRpm = 700f, RedlineRpm = 2400f, StallRpm = 420f;
        /// <summary>Torque peak as a fraction of the idle..redline span (0 = idle, 1 = redline).</summary>
        public float PeakTorquePos01 = 0.45f;
        /// <summary>Time the drive is cut while a gear changes.</summary>
        public float ShiftTimeS = 0.35f;
        /// <summary>Automatic only: up-shift above this fraction of redline, down-shift below the other.</summary>
        public float AutoUpshift01 = 0.82f, AutoDownshift01 = 0.38f;

        public int GearCount => GearRatios == null ? 0 : GearRatios.Length;
        /// <summary>-1 is reverse, 0 (neutral) has none.</summary>
        public float TotalRatio(int gear) => gear == -1 && GearCount > 0 ? GearRatios[0] * FinalDrive : gear < 1 || gear > GearCount ? 0f : GearRatios[gear - 1] * FinalDrive;


        public TransmissionSpec Clone() { var c = (TransmissionSpec)MemberwiseClone(); c.GearRatios = GearRatios == null ? null : (float[])GearRatios.Clone(); return c; }

        /// <summary>Data validity (used by the profile data tests): descending positive ratios, idle &lt; redline, stall &lt; idle.</summary>
        public bool IsValid(out string why)
        {
            why = null;
            if (GearCount < 1) { why = "no gears"; return false; }
            for (int i = 0; i < GearCount; i++) { if (!(GearRatios[i] > 0f)) { why = "ratio " + i; return false; } if (i > 0 && !(GearRatios[i] < GearRatios[i - 1])) { why = "ratios not descending"; return false; } }
            if (!(FinalDrive > 0f) || !(WheelRadiusM > 0f)) { why = "final drive or wheel radius"; return false; }
            if (!(IdleRpm > 0f) || !(RedlineRpm > IdleRpm) || !(StallRpm > 0f) || !(StallRpm < IdleRpm)) { why = "rpm order"; return false; }
            if (!(PeakTorquePos01 > 0f && PeakTorquePos01 < 1f) || !(ShiftTimeS >= 0f) || !(AutoDownshift01 < AutoUpshift01)) { why = "curve or shift data"; return false; }
            return true;
        }
    }

    /// <summary>One tick of gearbox input. ShiftUp/ShiftDown are one-tick pulses (edge detection happens in the input adapter); ClutchPedal is 0 (released) .. 1 (fully pressed).</summary>
    public struct DriveTrainInput { public float Throttle01, Brake01, WheelSpeedMps, ClutchPedal01; public bool ShiftUp, ShiftDown; }

    /// <summary>
    /// Pure, fixed-step, allocation-free drivetrain: engine rpm, gear, clutch, stall and a traction factor that scales the bus's acceleration.
    /// AUTOMATIC (default): gear and rpm are simulated (so engine sound and HUD can use them) but <see cref="TorqueFactor"/> is always 1, so vehicle behaviour is
    /// identical to a bus without a drivetrain. MANUAL: neutral start, edge-triggered shifts that need the clutch, stall, launch slip, rev-match jolts, torque curve.
    /// <see cref="ForceAutomatic"/> lets an unmanned (Clunky Auto) driver run a manual bus without ever stalling.
    /// </summary>
    public sealed class DriveTrain
    {
        public const float ClutchRateSec = 0.15f, RestartDelayS = 0.8f, GrindClutchLimit = 0.6f, RestartClutchMin = 0.8f, OverRevRefuse = 1.10f;
        /// <summary>AutoClutch: road speed (m/s) below which gears 1 and 2 slip the virtual clutch.</summary>
        public const float LaunchSlipMps = 1.5f;
        /// <summary>The selector counts a bus slower than this (m/s) as standing.</summary>
        public const float StandstillMps = 0.5f;

        public TransmissionSpec Spec { get; }
        public int Gear { get; private set; }            // -1 = reverse, 0 = neutral, 1..GearCount
        public float Rpm { get; private set; }
        public float Clutch01 { get; private set; }      // 0 = engaged, 1 = fully disengaged (smoothed pedal)
        public bool Stalled { get; private set; }
        public bool Shifting => _shiftTimer > 0f;
        public float TorqueFactor { get; private set; } = 1f;
        public float EngineLoad01 { get; private set; }
        public float ClutchSlip01 { get; private set; }
        /// <summary>True while the engine turns above redline (over-revving); heat consumers add a penalty.</summary>
        public bool OverRev { get; private set; }
        /// <summary>One-tick longitudinal acceleration impulse (m/s^2, negative = the bus is jerked backwards) from a clutch drop, grind or stall. Feed into the bus's local acceleration.</summary>
        public float Jolt { get; private set; }
        /// <summary>Counters for HUD/feedback (monotonic).</summary>
        public int Grinds { get; private set; }
        public int Stalls { get; private set; }
        public int RefusedDownshifts { get; private set; }
        public bool ForceAutomatic { get; set; }
        /// <summary>Lever assist for manual mode: the clutch pedal is ignored, a shift never grinds or jolts, and a stall restarts by itself after RestartDelayS and leaves the lever in neutral. Off by default (the pedal model is unchanged).</summary>
        public bool AutoClutch { get; set; }
        /// <summary>Number of gear changes made through a shift pulse (monotonic; refused or no-op pulses do not count).</summary>
        public int ShiftCount { get; private set; }
        /// <summary>+1 after an up-shift, -1 after a down-shift, 0 before the first shift.</summary>
        public int LastShiftDir { get; private set; }
        public bool IsManual => Spec.Mode == TransmissionMode.Manual && !ForceAutomatic;
        public float Rpm01 => Clamp((Rpm - Spec.IdleRpm) / (Spec.RedlineRpm - Spec.IdleRpm), 0f, 1f);

        float _shiftTimer, _restartTimer; TransmissionMode _lastMode;

        public DriveTrain(TransmissionSpec spec)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            if (!spec.IsValid(out var why)) throw new ArgumentException("invalid transmission spec: " + why, nameof(spec));
            Gear = spec.Mode == TransmissionMode.Manual ? 0 : 1; Rpm = spec.IdleRpm; _lastMode = spec.Mode;
        }

        public void Reset() { Gear = Spec.Mode == TransmissionMode.Manual ? 0 : 1; Rpm = Spec.IdleRpm; Clutch01 = 0f; Stalled = false; _shiftTimer = _restartTimer = 0f; _prevEngage = 1f; TorqueFactor = 1f; Jolt = 0f; OverRev = false; ClutchSlip01 = EngineLoad01 = 0f; }

        /// <summary>Switches this drivetrain's spec between Automatic and Manual and restarts the gearbox. A manual start while rolling picks the best-fit gear (see <see cref="BestGearFor"/>) instead of neutral. Mutates Spec, so only call it on a spec you own (a clone).</summary>
        public void ChangeMode(TransmissionMode mode, float speedMps = 0f)
        {
            Spec.Mode = mode; Reset(); _lastMode = mode;
            if (mode == TransmissionMode.Manual) { Gear = BestGearFor(speedMps); Rpm = Math.Max(Spec.IdleRpm, Math.Min(Spec.RedlineRpm, WheelRpm(Gear, speedMps))); }
        }

        /// <summary>The gear a driver would be in at this road speed: neutral when (almost) standing, otherwise the highest gear that still keeps the engine above the automatic down-shift point.</summary>
        public int BestGearFor(float speedMps)
        {
            if (!(speedMps >= 1f)) return 0;
            int best = 1;
            for (int g = 2; g <= Spec.GearCount; g++) if (WheelRpm(g, speedMps) >= Spec.AutoDownshift01 * Spec.RedlineRpm) best = g;
            return best;
        }

        /// <summary>Engine rpm the wheels would force in the given gear at this road speed.</summary>
        public float WheelRpm(int gear, float speedMps) => Spec.TotalRatio(gear) * Math.Max(0f, speedMps) / (2f * (float)Math.PI * Spec.WheelRadiusM) * 60f;

        /// <summary>Normalised engine torque (0..1) at this rpm: parabola, 0.35 at idle and redline, 1 at the peak; 0 above redline (limiter).</summary>
        public float TorqueCurve(float rpm)
        {
            if (rpm > Spec.RedlineRpm) return 0f;
            float peak = Spec.IdleRpm + Spec.PeakTorquePos01 * (Spec.RedlineRpm - Spec.IdleRpm);
            float x = rpm < peak ? (rpm - peak) / (peak - Spec.IdleRpm) : (rpm - peak) / (Spec.RedlineRpm - peak);
            return Clamp(1f - 0.65f * x * x, 0.2f, 1f);
        }

        public void Update(float dt, DriveTrainInput i)
        {
            if (Spec.Mode != _lastMode) { Reset(); _lastMode = Spec.Mode; }
            Jolt = 0f;
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            float thr = Clamp01(i.Throttle01), brk = Clamp01(i.Brake01), v = Clamp(i.WheelSpeedMps, 0f, 200f), pedal = Clamp01(i.ClutchPedal01);
            if (_shiftTimer > 0f) _shiftTimer = Math.Max(0f, _shiftTimer - dt);
            if (ForceAutomatic || Spec.Mode == TransmissionMode.Automatic) UpdateAutomatic(dt, thr, v);
            else UpdateManual(dt, thr, brk, v, pedal, i.ShiftUp, i.ShiftDown);
            OverRev = Rpm > Spec.RedlineRpm * 1.001f;
        }

        /// <summary>
        /// The selector: straight to a gear (-1 reverse, 0 neutral, 1..GearCount), if the road speed can take it.
        /// Manual mode only. A refusal changes nothing and says why.
        /// </summary>
        public GearChoice SelectGear(int gear, float signedSpeedMps)
        {
            if (Spec.Mode != TransmissionMode.Manual || gear < -1 || gear > Spec.GearCount) return GearChoice.Unavailable;
            if (gear == Gear) return GearChoice.Same;
            if (_shiftTimer > 0f || (Stalled && gear != 0)) return GearChoice.Busy;
            float v = float.IsNaN(signedSpeedMps) ? 0f : signedSpeedMps;
            if (gear == -1 && Math.Abs(v) > StandstillMps) return GearChoice.Moving;
            if (gear > 0)
            {
                if (v < -StandstillMps) return GearChoice.Moving;
                float wheel = WheelRpm(gear, v);
                if (wheel > Spec.RedlineRpm * OverRevRefuse) { RefusedDownshifts++; return GearChoice.TooFast; }
                if (gear > 2 && wheel < Spec.StallRpm) return GearChoice.TooSlow;      // third and up only stall from here
            }
            LastShiftDir = gear > Gear ? 1 : -1; Gear = gear; _shiftTimer = Spec.ShiftTimeS; ShiftCount++;
            return GearChoice.Selected;
        }

        /// <summary>A copy of somebody else's gearbox takes over their gear, whatever the speed (client prediction).</summary>
        public void Adopt(int gear) { if (Spec.Mode == TransmissionMode.Manual) Gear = gear < -1 ? -1 : gear > Spec.GearCount ? Spec.GearCount : gear; }

        // ------------------------------------------------------------------ automatic
        void UpdateAutomatic(float dt, float thr, float v)
        {
            Stalled = false; _restartTimer = 0f; Clutch01 = Approach(Clutch01, 0f, dt / ClutchRateSec); ClutchSlip01 = 0f;
            if (Gear < 1) Gear = 1;
            if (_shiftTimer <= 0f)
            {
                int n = Spec.GearCount; float rpmNow = WheelRpm(Gear, v);
                if (Gear < n && rpmNow > Spec.AutoUpshift01 * Spec.RedlineRpm && thr > 0.02f && WheelRpm(Gear + 1, v) > Spec.AutoDownshift01 * Spec.RedlineRpm + 100f) { Gear++; _shiftTimer = Spec.ShiftTimeS; }
                else if (Gear > 1 && (rpmNow < Spec.AutoDownshift01 * Spec.RedlineRpm || (thr > 0.9f && rpmNow < 0.45f * Spec.RedlineRpm)) && WheelRpm(Gear - 1, v) < Spec.AutoUpshift01 * Spec.RedlineRpm) { Gear--; _shiftTimer = Spec.ShiftTimeS; }
            }
            // torque-converter feel: the engine idles up with throttle at low road speed, otherwise follows the wheels
            float launch = Spec.IdleRpm + thr * 0.35f * (Spec.RedlineRpm - Spec.IdleRpm);
            float target = Math.Min(Spec.RedlineRpm, Math.Max(Math.Max(Spec.IdleRpm, WheelRpm(Gear, v)), v < 3f ? launch : Spec.IdleRpm));
            Rpm += (target - Rpm) * Math.Min(1f, dt * 10f);
            TorqueFactor = 1f; EngineLoad01 = Clamp01(thr * (1.1f - 0.6f * Rpm01));
        }

        // ------------------------------------------------------------------ manual
        void UpdateManual(float dt, float thr, float brk, float v, float pedal, bool up, bool down)
        {
            if (AutoClutch) pedal = 0f;
            Clutch01 = Approach(Clutch01, pedal, dt / ClutchRateSec);
            float engage = 1f - Clutch01, idle = Spec.IdleRpm, red = Spec.RedlineRpm;

            if (Stalled)
            {
                Rpm = Math.Max(0f, Rpm - 3000f * dt); TorqueFactor = 0f; EngineLoad01 = 0f; ClutchSlip01 = 0f;
                bool ready = AutoClutch || Clutch01 >= RestartClutchMin || Gear == 0;
                _restartTimer = ready ? _restartTimer + dt : 0f;
                if (_restartTimer >= RestartDelayS) { Stalled = false; _restartTimer = 0f; Rpm = idle; if (AutoClutch) Gear = 0; /* the lever drops to neutral so the restarted engine cannot stall again at once */ }
                return;
            }

            // shifts: one gear per pulse, clutch must be pressed, never during a shift in progress
            if ((up || down) && _shiftTimer <= 0f)
            {
                if (!AutoClutch && Clutch01 < GrindClutchLimit) { Grinds++; Jolt = Math.Min(Jolt, -1.5f); }
                else
                {
                    int n = Spec.GearCount, ng = up ? Math.Min(n, Gear + 1) : Math.Max(Math.Min(0, Gear), Gear - 1);
                    if (ng != Gear)
                    {
                        if (!up && ng >= 1 && WheelRpm(ng, v) > red * OverRevRefuse) RefusedDownshifts++;      // money-shift protection is for DOWNshifts only (GEARBOX.md); selecting a gear from neutral or going up never raises the revs
                        else { Gear = ng; _shiftTimer = Spec.ShiftTimeS; ShiftCount++; LastShiftDir = up ? 1 : -1; }
                    }
                }
            }

            float free = idle + thr * 0.9f * (red - idle);          // revs with nothing attached
            bool inGear = Gear != 0 && _shiftTimer <= 0f;
            float wheel = Gear != 0 ? WheelRpm(Gear, v) : 0f;
            float prevEngage = _prevEngage; _prevEngage = engage;
            if (!inGear)
            {
                Rpm += (free - Rpm) * Math.Min(1f, dt * 8f); TorqueFactor = 0f; ClutchSlip01 = 0f;
                if (Rpm > red) Rpm = red;
            }
            else
            {
                // blend between free revving and wheel-locked: full engagement locks the engine to the wheels
                float lockW = engage * engage;
                // lever assist: in the two lowest gears the virtual clutch slips below LaunchSlipMps so pulling away from a stop does not stall; higher gears stay locked (lugging still stalls)
                if (AutoClutch && Gear <= 2) lockW = Math.Min(lockW, Clamp01(v / LaunchSlipMps));
                float target = free * (1f - lockW) + wheel * lockW;
                // a drop of the clutch at mismatched rpm jerks the bus (rev-match quality)
                float dE = engage - prevEngage;
                if (dE > 0f && !AutoClutch) { float mism = Clamp01(Math.Abs(free - wheel) / (red - idle)); Jolt = Math.Min(Jolt, -Math.Min(6f, mism * dE * 90f)); }
                Rpm += (target - Rpm) * Math.Min(1f, dt * (lockW > 0.9f ? 40f : 12f));
                ClutchSlip01 = Clamp01(Math.Abs(free - wheel) / (red - idle)) * (1f - lockW) * engage * 4f; ClutchSlip01 = Math.Min(1f, ClutchSlip01);
                if (Rpm < Spec.StallRpm && engage > 0.3f) { Stalled = true; Stalls++; Jolt = Math.Min(Jolt, -3f); TorqueFactor = 0f; _restartTimer = 0f; return; }
                if (Rpm > red * 1.15f) Rpm = red * 1.15f;
                // traction: torque curve x gear ratio relative to a reference (0.8 x second gear), times how much of the clutch bites
                float refRatio = Spec.TotalRatio(Math.Min(2, Spec.GearCount)) * 0.8f;
                TorqueFactor = Clamp01(TorqueCurve(Rpm) * Spec.TotalRatio(Gear) / refRatio * Math.Min(1f, engage * 1.5f));
            }
            if (Rpm < idle && !Stalled && Gear == 0) Rpm = idle;
            EngineLoad01 = Clamp01(thr * (1.1f - 0.6f * Rpm01));
        }
        float _prevEngage = 1f;

        static float Clamp(float v, float lo, float hi) => float.IsNaN(v) ? lo : Math.Min(hi, Math.Max(lo, v));
        static float Clamp01(float v) => Clamp(v, 0f, 1f);
        static float Approach(float cur, float target, float maxStep) => cur < target ? Math.Min(target, cur + maxStep) : Math.Max(target, cur - maxStep);
    }
}
