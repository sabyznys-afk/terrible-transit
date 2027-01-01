using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Sim;

namespace TerribleTransit.Fleet
{
    /// <summary>The joint of an articulated bus. Metres along the bus, measured from the driven reference point (the layout origin).</summary>
    public sealed class ArticulationSpec
    {
        /// <summary>The joint is this far behind the reference point.</summary>
        public float HitchBehindM;
        /// <summary>From the joint to the axle of the rear section.</summary>
        public float HitchToAxleM;
        /// <summary>The furthest the joint folds.</summary>
        public float MaxJointDeg = 54f;
    }

    /// <summary>
    /// One bus the fleet adds: what it is besides its interior, which is the layout file. Every number is ASSUMED for play,
    /// none was measured from a real vehicle or a playtest.
    /// <para><see cref="BaseType"/> is what the frozen contracts see (there is no enum value of its own); the id, the handling
    /// profile's id and the layout are what tell the buses apart.</para>
    /// </summary>
    public sealed class VehicleSpec
    {
        public string Id, LayoutName, RouteNote;
        public BusType BaseType;
        public HandlingProfile Handling;
        public float LengthM, WidthM, HeightM;
        public int Seats, Standing, Doors;
        /// <summary>The numbers of a FuelSpec (Stations/FuelModel.cs).</summary>
        public float TankLitres, FuelFactor, EmptyKg;
        /// <summary>How hard each system takes what the road does to it, indexed by <see cref="BusSystem"/>; 1 is the city bus.</summary>
        public float[] WearScale;
        public double Price;
        public int MinStage, MinRank;
        /// <summary>The generated scenario lines (CityGen/RoadScenarios) the company lets this bus serve.</summary>
        public string[] Scenarios;
        /// <summary>Axle positions along the layout, for art and for the joint.</summary>
        public float FrontAxleZ, RearAxleZ;
        public ArticulationSpec Joint;

        public int Capacity => Seats + Standing;
        /// <summary>The garage's item id (Meta/Garage.cs).</summary>
        public string ItemId => "bus." + Id;
        public string LayoutFile => LayoutName + "_layout.json";
        /// <summary>The half length and half width of the layout (the cabin); free driving adds its own slack to them.</summary>
        public float HalfLength => (LengthM - 0.28f) / 2f;
        public float HalfWidth => (WidthM - 0.19f) / 2f;

        /// <summary>The pace the turning numbers are quoted at.</summary>
        public const float WalkingPaceMps = 2f;

        /// <summary>
        /// Radius of the reference point at full lock and walking pace: wheelbase over the tangent of the lock the wheel has at
        /// that speed. The lock already fades from a standstill (BicycleModel.SteerLimitRad), so this is a little wider than
        /// the standing circle the route planner reads (RoadScenarioDrive.TightestRadiusM).
        /// </summary>
        public double TurningRadiusM => Handling.WheelbaseM / Math.Tan(BicycleModel.SteerLimitRad(WalkingPaceMps, Handling.MaxSteerDeg, Handling.HighSpeedSteerDeg, Handling.SteerFadeSpeedMps));

        /// <summary>Radius swept by the outer front corner at full lock.</summary>
        public double OuterTurningRadiusM
        {
            get { double r = TurningRadiusM + WidthM / 2.0, nose = LengthM / 2.0 + Math.Max(0f, Handling.RearAxleM); return Math.Sqrt(r * r + nose * nose); }
        }

        /// <summary>Radius of the innermost side at full lock; on an articulated bus the rear section cuts further in.</summary>
        public double InnerTurningRadiusM => (Joint == null ? TurningRadiusM : Articulation.SteadyAxleRadius(TurningRadiusM, Joint.HitchBehindM, Joint.HitchToAxleM)) - WidthM / 2.0;

        public bool MayServe(string scenarioId) => Array.IndexOf(Scenarios, scenarioId) >= 0;

        /// <summary>Wear this bus takes where the city bus would take <paramref name="amount"/>.</summary>
        public float Wear(BusSystem system, float amount) => amount * WearScale[(int)system];
    }

    /// <summary>
    /// The buses added beside the five of the game (minibus, city, regional, highway, party). Handling is held in the same
    /// <see cref="HandlingProfile"/> the driving model already reads; <see cref="HandlingById"/> answers for the new ids.
    /// </summary>
    public static class FleetCatalog
    {
        static TransmissionSpec Box(float[] ratios, float finalDrive, float wheel, float redline = 2400f, float shift = 0.35f) =>
            new TransmissionSpec { GearRatios = ratios, FinalDrive = finalDrive, WheelRadiusM = wheel, RedlineRpm = redline, ShiftTimeS = shift };

        /// <summary>Narrow low-floor midibus for the old streets: the tightest circle of the fleet, slow and light.</summary>
        public static readonly VehicleSpec Hopper = new VehicleSpec
        {
            Id = "hopper", LayoutName = "hopper_bus", BaseType = BusType.Minibus,
            Handling = new HandlingProfile { Id = "hopper", Type = BusType.Minibus, MaxAccelMps2 = 2.9f, MaxBrakeMps2 = 5.6f, MaxSpeedMps = 19f, LurchK = 1.5f, SteerRateMps = 1.6f, RearAxleM = 2.5f, WheelbaseM = 4.4f, MaxSteerDeg = 49f, HighSpeedSteerDeg = 8f, SteerFadeSpeedMps = 19f, SteerRateDegPerSec = 70f, MaxLatAccelMps2 = 4.4f, Transmission = Box(new[] { 3.6f, 2.1f, 1.4f, 1.0f, 0.82f }, 4.6f, 0.36f, 3000f) },
            LengthM = 9.2f, WidthM = 2.32f, HeightM = 3.1f, Seats = 11, Standing = 7, Doors = 2,
            TankLitres = 80f, FuelFactor = 0.72f, EmptyKg = 6200f,
            //                  engine tyres brakes door lights
            WearScale = new[] { 1.0f, 1.25f, 0.9f, 1.1f, 1.1f },
            Price = 2200, MinStage = 0, MinRank = 3,
            Scenarios = new[] { "old_town", "north_run", "east_side" }, RouteNote = "Town streets; governed to 68 km/h, not for fast country lines.",
            FrontAxleZ = 1.9f, RearAxleZ = -2.5f,
        };

        /// <summary>An older-generation bus: high floor, heavy wheel, drum brakes and a thirsty engine, but cheap and solid.</summary>
        public static readonly VehicleSpec Heritage = new VehicleSpec
        {
            Id = "heritage", LayoutName = "heritage_bus", BaseType = BusType.CityBus,
            Handling = new HandlingProfile { Id = "heritage", Type = BusType.CityBus, MaxAccelMps2 = 1.7f, MaxBrakeMps2 = 3.4f, MaxSpeedMps = 20f, LurchK = 2.2f, SteerRateMps = 0.9f, RearAxleM = 2.8f, WheelbaseM = 5.5f, MaxSteerDeg = 36f, HighSpeedSteerDeg = 6f, SteerFadeSpeedMps = 20f, SteerRateDegPerSec = 30f, MaxLatAccelMps2 = 3.4f, Transmission = Box(new[] { 4.6f, 2.6f, 1.6f, 1.0f }, 4.5f, 0.50f, 2000f, 0.9f) },
            LengthM = 10.6f, WidthM = 2.45f, HeightM = 3.46f, Seats = 18, Standing = 6, Doors = 2,
            TankLitres = 130f, FuelFactor = 1.4f, EmptyKg = 9500f,
            WearScale = new[] { 1.5f, 1.0f, 1.6f, 1.3f, 0.8f },
            Price = 900, MinStage = 0, MinRank = 2,
            Scenarios = new[] { "old_town", "north_run", "east_side" }, RouteNote = "Any town line; three steps at each door slow the boarding.",
            FrontAxleZ = 2.7f, RearAxleZ = -2.8f,
        };

        /// <summary>The 18 m articulated bus: the most people, three doors, a rear section that cuts the corners.</summary>
        public static readonly VehicleSpec Articulated = new VehicleSpec
        {
            Id = "articulated", LayoutName = "articulated_bus", BaseType = BusType.CityBus,
            Handling = new HandlingProfile { Id = "articulated", Type = BusType.CityBus, MaxAccelMps2 = 1.8f, MaxBrakeMps2 = 4.3f, MaxSpeedMps = 21f, LurchK = 1.9f, SteerRateMps = 0.9f, RearAxleM = 0f, WheelbaseM = 5.9f, MaxSteerDeg = 38f, HighSpeedSteerDeg = 5f, SteerFadeSpeedMps = 21f, SteerRateDegPerSec = 40f, MaxLatAccelMps2 = 3.6f, Transmission = Box(new[] { 5.6f, 3.6f, 2.3f, 1.7f, 1.35f, 1.0f }, 4.7f, 0.48f, 2200f) },
            LengthM = 18f, WidthM = 2.55f, HeightM = 3.1f, Seats = 38, Standing = 18, Doors = 3,
            TankLitres = 250f, FuelFactor = 1.55f, EmptyKg = 17500f,
            WearScale = new[] { 1.15f, 1.35f, 1.25f, 1.3f, 1.0f },
            Price = 9500, MinStage = 2, MinRank = 7,
            // not old_town: no route of the first 8 seeds fits its 18 m; not north_run: the rear section met something on seed 1
            Scenarios = new[] { "east_side" }, RouteNote = "Trunk lines with many riders; too long for the old town and the north run.",
            FrontAxleZ = 6.15f, RearAxleZ = -5.75f,
            Joint = new ArticulationSpec { HitchBehindM = 1.65f, HitchToAxleM = 4.1f, MaxJointDeg = 54f },
        };

        public static IReadOnlyList<VehicleSpec> All { get; } = Array.AsReadOnly(new[] { Hopper, Heritage, Articulated });

        public static VehicleSpec ById(string id)
        {
            foreach (var s in All) if (s.Id == id) return s;
            return null;
        }

        /// <summary>The handling of a profile id, the fleet's own or one of the game's; null when neither knows it.</summary>
        public static HandlingProfile HandlingById(string id) => ById(id)?.Handling ?? HandlingProfiles.ById(id);
    }
}
