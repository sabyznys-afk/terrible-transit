using System;
using TerribleTransit.Contracts;

namespace TerribleTransit.Stations
{
    public enum SpeedState { Ok, Near, Over }

    /// <summary>A localisable line: string-table key plus format arguments. The model never holds display text.</summary>
    public readonly struct HudLine
    {
        public readonly string Key; public readonly object[] Args;
        public HudLine(string key, params object[] args) { Key = key; Args = args ?? Array.Empty<object>(); }
        public bool IsEmpty => Key == null;
    }

    /// <summary>
    /// Pure-C# model of the driver HUD (C10). Inputs: IBusState, IRouteSource stops, the speed limit, degraded flag, handling profile.
    /// Outputs: numbers, warning states and localisation keys only. No fuel/heat (mechanic station owns those). Thresholds PROVISIONAL.
    /// </summary>
    public sealed class DriverHudModel
    {
        public const float NearLimitFraction = StationDefaults.NearLimitFraction, OverLimitToleranceKph = StationDefaults.OverLimitToleranceKph, MaxStopSearchM = 5000f;
        public int SpeedKph { get; private set; }
        public int SpeedLimitKph { get; private set; }
        public SpeedState SpeedState { get; private set; }
        public bool HasNextStop { get; private set; }
        public int NextStopMeters { get; private set; }
        public bool DegradedInput { get; private set; }
        public string ProfileKey { get; private set; } = "hud.driver.profile.unknown";

        public HudLine SpeedLine => new HudLine("hud.speed", SpeedKph);
        public HudLine LimitLine => new HudLine("hud.driver.limit", SpeedLimitKph);
        public HudLine ProfileLine => new HudLine("hud.driver.profile", ProfileKey);   // arg 0 is a KEY the view resolves
        public HudLine NextStopLine => HasNextStop ? new HudLine("hud.stop_next", NextStopMeters) : new HudLine("hud.driver.no_stop");
        public HudLine OverLimitLine => SpeedState == SpeedState.Over ? new HudLine("hud.driver.over_limit") : default;
        public HudLine NearLimitLine => SpeedState == SpeedState.Near ? new HudLine("hud.driver.near_limit") : default;
        public HudLine DegradedLine => DegradedInput ? new HudLine("hud.driver.degraded") : default;

        /// <summary>Gearbox readout (manual gearbox option only; empty in automatic, so nothing changes for a bus that shifts itself).</summary>
        public const float RedlineRpm01 = 0.92f;
        public bool ManualGearbox { get; private set; }
        public int Gear { get; private set; }
        public bool EngineStalled { get; private set; }
        public float Rpm01 { get; private set; }
        public bool AtRedline => ManualGearbox && !EngineStalled && Rpm01 > RedlineRpm01 && Gear >= 1;
        /// <summary>Calm gear line: neutral or the gear. Empty in automatic, while stalled, and at the redline (the alert line takes over).</summary>
        public HudLine GearLine => !ManualGearbox || EngineStalled || AtRedline ? default : Gear == -1 ? new HudLine("hud.gear.reverse") : Gear < 1 ? new HudLine("hud.gear.neutral") : new HudLine("hud.gear", Gear);
        /// <summary>Alert gear line (danger colour): the engine stalled, or the revs are at the limiter.</summary>
        public HudLine GearAlertLine => !ManualGearbox ? default : EngineStalled ? new HudLine("hud.gear.stalled") : AtRedline ? new HudLine("hud.gear", Gear) : default;

        DoorState? _door; string _doorKey;
        /// <summary>The state of the doors and the key that moves them; empty until told.</summary>
        public HudLine DoorLine => !_door.HasValue ? default : new HudLine(_door == DoorState.Open ? "hud.door.open" : _door == DoorState.Closed ? "hud.door.closed"
            : _door == DoorState.Jammed ? "hud.door.jammed" : "hud.door.moving", _doorKey);
        public void UpdateDoor(DoorState? door, string keyGlyph) { _door = door; _doorKey = keyGlyph; }

        public void UpdateGear(bool manual, int gear, bool stalled, float rpm01)
        {
            ManualGearbox = manual; Gear = gear == -1 ? -1 : Math.Max(0, gear); EngineStalled = stalled; Rpm01 = Safe(rpm01);
        }
        public void UpdateGear(DrivingController c) { if (c == null) UpdateGear(false, 0, false, 0f); else UpdateGear(c.IsManual, c.Gear, c.Stalled, c.Rpm01); }

        public void Update(IBusState bus, IRouteSource route, float speedLimitMps, bool degraded)
        {
            DegradedInput = degraded;
            if (bus == null) { SpeedKph = 0; HasNextStop = false; SpeedState = SpeedState.Ok; return; }
            SetSpeed(bus.SpeedKph, bus.HandlingProfileId, speedLimitMps);
            var d = DistanceToNextStop(bus, route); HasNextStop = d.HasValue; NextStopMeters = d.HasValue ? (int)Math.Round(d.Value) : 0;
        }

        /// <summary>A client's HUD: only the speed is the host's; the next stop is on the shift panels.</summary>
        public void UpdateSeen(float speedKph, string profileId, float speedLimitMps)
        {
            DegradedInput = false; HasNextStop = false; NextStopMeters = 0; UpdateGear(false, 0, false, 0f);      // the client is not told the host's gear
            SetSpeed(speedKph, profileId, speedLimitMps);
        }

        void SetSpeed(float speedKph, string profileId, float speedLimitMps)
        {
            float kph = Safe(speedKph), limKph = Safe(speedLimitMps) * 3.6f;
            SpeedKph = (int)Math.Round(kph); SpeedLimitKph = (int)Math.Round(limKph);
            SpeedState = limKph <= 0f ? SpeedState.Ok : kph > limKph + StationTuning.Active.OverLimitToleranceKph ? SpeedState.Over : kph >= limKph * StationTuning.Active.NearLimitFraction ? SpeedState.Near : SpeedState.Ok;
            ProfileKey = string.IsNullOrEmpty(profileId) ? "hud.driver.profile.unknown" : "hud.driver.profile." + profileId;
        }

        static float Safe(float v) => float.IsNaN(v) || float.IsInfinity(v) || v < 0f ? 0f : Math.Min(v, 1e6f);   // 1e6 kph/mps is far beyond any bus; keeps the (int) casts in range

        /// <summary>Metres along the route from the bus to the next stop ahead (null if none within MaxStopSearchM or no route).</summary>
        public static float? DistanceToNextStop(IBusState bus, IRouteSource route)
        {
            if (bus == null || route == null || route.ChunkCount < 1) return null;
            float dist = 0f, t0 = Math.Min(1f, Math.Max(0f, bus.RouteT));
            for (int c = bus.RouteChunk; c < route.ChunkCount && dist <= MaxStopSearchM; c++)
            {
                var info = route.GetChunk(c); if (!info.IsOk) return null; float len = info.Value.LengthMeters;
                var stops = route.StopPositions(c);
                if (stops != null) for (int i = 0; i < stops.Count; i++) { float t = stops[i]; if (c > bus.RouteChunk || t > t0) { float d = dist + (t - (c == bus.RouteChunk ? t0 : 0f)) * len; return d <= MaxStopSearchM ? d : (float?)null; } }
                dist += (1f - (c == bus.RouteChunk ? t0 : 0f)) * len;
            }
            return null;
        }
    }
}
