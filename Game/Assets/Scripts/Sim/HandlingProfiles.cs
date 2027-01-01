using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Sim
{
    /// <summary>Handling numbers per bus type. PLACEHOLDER values for tuning in B/G playtests; ids are stable keys for IBusState.HandlingProfileId.</summary>
    public sealed class HandlingProfile
    {
        public string Id; public BusType Type;
        public float MaxAccelMps2, MaxBrakeMps2, MaxSpeedMps, LurchK;
        /// <summary>LEGACY (sideways-slide steering, no longer read by the follower); kept so old data and tests still compile.</summary>
        public float SteerRateMps;
        // ---- steering (kinematic bicycle model; ASSUMED values, not measured) ----
        /// <summary>Axle distance (m): yaw rate = v * tan(steer) / WheelbaseM.</summary>
        public float WheelbaseM = 7.4f;
        /// <summary>How far the rear axle is behind the middle of the body (m): half the length less the rear overhang. Free
        /// driving turns about it, so the rear cuts inside a bend and the nose swings wide.</summary>
        public float RearAxleM = 3.0f;
        /// <summary>Front wheel lock at standstill / at SteerFadeSpeedMps and above (degrees). The limit fades linearly between the two.</summary>
        public float MaxSteerDeg = 32f, HighSpeedSteerDeg = 6f, SteerFadeSpeedMps = 25f;
        /// <summary>How fast the front wheels move (deg/s).</summary>
        public float SteerRateDegPerSec = 60f;
        /// <summary>Grip limit: beyond this lateral acceleration (m/s^2) the bus understeers (yaw rate is capped).</summary>
        public float MaxLatAccelMps2 = 4.5f;
        // ---- drivetrain (see Documentation/GEARBOX.md) ----
        public TransmissionSpec Transmission = new TransmissionSpec();
        public float MaxSpeedKph => MaxSpeedMps * 3.6f;
    }

    public static class HandlingProfiles
    {
        public static readonly HandlingProfile Minibus = new HandlingProfile { Id = "minibus", Type = BusType.Minibus, MaxAccelMps2 = 3.4f, MaxBrakeMps2 = 6.0f, MaxSpeedMps = 25f, LurchK = 1.4f, SteerRateMps = 1.6f, RearAxleM = 2.55f, WheelbaseM = 3.6f, MaxSteerDeg = 36f, HighSpeedSteerDeg = 7f, SteerRateDegPerSec = 75f, MaxLatAccelMps2 = 5.5f, Transmission = new TransmissionSpec { GearRatios = new[] { 3.8f, 2.2f, 1.45f, 1.0f, 0.8f }, FinalDrive = 4.3f, WheelRadiusM = 0.38f, IdleRpm = 800f, RedlineRpm = 3200f, StallRpm = 480f } };
        public static readonly HandlingProfile City = new HandlingProfile { Id = "city", Type = BusType.CityBus, MaxAccelMps2 = 2.6f, MaxBrakeMps2 = 5.0f, MaxSpeedMps = 22f, LurchK = 1.6f, SteerRateMps = 1.2f, RearAxleM = 3.0f, WheelbaseM = 7.4f, MaxSteerDeg = 32f, HighSpeedSteerDeg = 6f, SteerRateDegPerSec = 55f, MaxLatAccelMps2 = 4.5f, Transmission = new TransmissionSpec() };
        public static readonly HandlingProfile Regional = new HandlingProfile { Id = "regional", Type = BusType.RegionalCoach, MaxAccelMps2 = 2.2f, MaxBrakeMps2 = 4.4f, MaxSpeedMps = 28f, LurchK = 1.7f, SteerRateMps = 1.0f, RearAxleM = 2.9f, WheelbaseM = 6.0f, MaxSteerDeg = 28f, HighSpeedSteerDeg = 5f, SteerRateDegPerSec = 45f, MaxLatAccelMps2 = 4.0f, Transmission = new TransmissionSpec { GearRatios = new[] { 4.2f, 2.5f, 1.6f, 1.15f, 0.85f, 0.7f }, FinalDrive = 3.9f, WheelRadiusM = 0.52f } };
        public static readonly HandlingProfile Highway = new HandlingProfile { Id = "highway", Type = BusType.HighwayCoach, MaxAccelMps2 = 1.9f, MaxBrakeMps2 = 4.0f, MaxSpeedMps = 33f, LurchK = 1.8f, SteerRateMps = 0.8f, RearAxleM = 3.1f, WheelbaseM = 7.0f, MaxSteerDeg = 26f, HighSpeedSteerDeg = 4f, SteerRateDegPerSec = 35f, MaxLatAccelMps2 = 3.8f, Transmission = new TransmissionSpec { GearRatios = new[] { 4.6f, 2.9f, 1.9f, 1.35f, 1.0f, 0.78f, 0.65f, 0.55f }, FinalDrive = 3.5f, WheelRadiusM = 0.52f, RedlineRpm = 2200f } };
        public static readonly HandlingProfile Party = new HandlingProfile { Id = "party", Type = BusType.PartyBus, MaxAccelMps2 = 2.0f, MaxBrakeMps2 = 3.6f, MaxSpeedMps = 20f, LurchK = 2.4f, SteerRateMps = 1.4f, RearAxleM = 2.75f, WheelbaseM = 6.0f, MaxSteerDeg = 30f, HighSpeedSteerDeg = 6f, SteerRateDegPerSec = 44f, MaxLatAccelMps2 = 3.5f, Transmission = new TransmissionSpec { GearRatios = new[] { 3.9f, 2.2f, 1.4f, 1.0f, 0.78f }, FinalDrive = 4.1f, WheelRadiusM = 0.45f } };

        public static HandlingProfile For(BusType t)
        {
            switch (t) { case BusType.Minibus: return Minibus; case BusType.CityBus: return City; case BusType.RegionalCoach: return Regional; case BusType.HighwayCoach: return Highway; default: return Party; }
        }
        public static HandlingProfile ById(string id)
        {
            foreach (var p in new[] { Minibus, City, Regional, Highway, Party }) if (p.Id == id) return p;
            return null;
        }
    }
}