using System;
using System.Collections.Generic;
using TerribleTransit.CityGen;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// EX-A: tells <see cref="AtmosphereAudio"/> what the shift looks like: the bus, speed, weather, riders, the district and road
    /// under the bus, and the stop coming up. Reads the replicated view and this machine's own world, so a joined player hears the
    /// same without any sound message.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>The atmosphere layer, once there has been a first frame.</summary>
        public AtmosphereAudio Atmosphere { get; private set; }
        const float PlaceSeconds = 0.5f;
        float _placeIn; string _district, _surface;
        int _announcedStop = -1;
        readonly List<int> _atmosphereAboard = new List<int>();

        void TickAtmosphere()
        {
            if (Audio == null) return;
            if (Atmosphere == null) { Atmosphere = AtmosphereAudio.Create(Audio.transform, Audio); Atmosphere.PaxAt = SomeoneAboard; }
            var s = new AtmosphereState
            {
                InShift = Bus != null && !InDepot && View != null && BusVisual != null && (Menu == null || Menu.OnShiftScreen),
                Paused = Menu != null && Menu.Open,
                Bus = DepotCatalog.AllBuses[Mathf.Clamp(ShiftBus, 0, DepotCatalog.AllBuses.Count - 1)].Id
            };
            if (s.InShift)
            {
                s.Night = IsNight; s.SpeedKph = View.SpeedKph; s.Aboard = View.Aboard;
                if (Weather != null) { var look = Weather.Look; s.Rain = look.Rain; s.Wetness = look.Wetness; }
                if ((_placeIn -= Time.deltaTime) <= 0f) { _placeIn = PlaceSeconds; FindPlace(); }
                s.District = _district; s.Surface = _surface ?? "asphalt";
                AnnounceNextStop();
            }
            else { _announcedStop = -1; _placeIn = 0f; }
            Atmosphere.Tick(s, Time.deltaTime);
        }

        void FindPlace()
        {
            var plan = City != null && City.Plan != null ? City.Plan.Masterplan : null;
            if (plan == null) { _district = null; _surface = null; return; }
            var at = BusVisual.position;
            var district = plan.DistrictAt(new P2(at.x, at.z));
            _district = AtmosphereAudio.DistrictKey(district.Name, district.Type);
            _surface = AtmosphereAudio.SurfaceKey(Math.Abs(at.z - Masterplan.RiverZ(at.x)) < plan.RiverHalfWidth + 2, district.Type);
        }

        // once per stop, on the way in: the fixed line's chime and phrase where the stop stands at one of that line's stops
        void AnnounceNextStop()
        {
            if (View.AwaitingHost || View.Finished) return;
            int next = View.NextStop;
            if (next < 0 || next == _announcedStop || View.Docked || View.NextStopDistance > AtmosphereAudio.AnnounceWithinM) return;
            _announcedStop = next;
            // a generated line knows where its stop stands; on the others it is about as far ahead as the view says
            double x, z;
            if (OnScenario && next < Scenario.Stops.Count) { var site = Scenario.Stops[next].Site.At; x = site.X; z = site.Z; }
            else { var ahead = BusVisual.position + BusVisual.forward * Mathf.Max(0f, View.NextStopDistance); x = ahead.x; z = ahead.z; }
            var line = AtmosphereAudio.NearestLineStop(x, z, AtmosphereAudio.StopMatchM, out var stop);
            Atmosphere.Announce(line?.Id, stop);
        }

        Vector3? SomeoneAboard(System.Random random)
        {
            if (View == null) return null;
            _atmosphereAboard.Clear();
            foreach (var p in View.Passengers) if (p.Stop < 0) _atmosphereAboard.Add(p.Id);
            return _atmosphereAboard.Count == 0 ? null : Audio.PassengerAt?.Invoke(_atmosphereAboard[random.Next(_atmosphereAboard.Count)]);
        }
    }
}
