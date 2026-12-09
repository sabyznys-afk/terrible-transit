using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Sim
{
    /// <summary>Handling numbers per bus type. PLACEHOLDER values for tuning in B/G playtests; ids are stable keys for IBusState.HandlingProfileId.</summary>
    public sealed class HandlingProfile
    {
        public string Id; public BusType Type;
        public float MaxAccelMps2, MaxBrakeMps2, MaxSpeedMps, LurchK, SteerRateMps;
        public float MaxSpeedKph => MaxSpeedMps * 3.6f;
    }

    public static class HandlingProfiles
    {
        public static readonly HandlingProfile Minibus = new HandlingProfile { Id = "minibus", Type = BusType.Minibus, MaxAccelMps2 = 3.4f, MaxBrakeMps2 = 6.0f, MaxSpeedMps = 25f, LurchK = 1.4f, SteerRateMps = 1.6f };
        public static readonly HandlingProfile City = new HandlingProfile { Id = "city", Type = BusType.CityBus, MaxAccelMps2 = 2.6f, MaxBrakeMps2 = 5.0f, MaxSpeedMps = 22f, LurchK = 1.6f, SteerRateMps = 1.2f };
        public static readonly HandlingProfile Regional = new HandlingProfile { Id = "regional", Type = BusType.RegionalCoach, MaxAccelMps2 = 2.2f, MaxBrakeMps2 = 4.4f, MaxSpeedMps = 28f, LurchK = 1.7f, SteerRateMps = 1.0f };
        public static readonly HandlingProfile Highway = new HandlingProfile { Id = "highway", Type = BusType.HighwayCoach, MaxAccelMps2 = 1.9f, MaxBrakeMps2 = 4.0f, MaxSpeedMps = 33f, LurchK = 1.8f, SteerRateMps = 0.8f };
        public static readonly HandlingProfile Party = new HandlingProfile { Id = "party", Type = BusType.PartyBus, MaxAccelMps2 = 2.0f, MaxBrakeMps2 = 3.6f, MaxSpeedMps = 20f, LurchK = 2.4f, SteerRateMps = 1.4f };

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