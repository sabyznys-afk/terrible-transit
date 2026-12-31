using System.Collections.Generic;
using TerribleTransit.Audio;
using TerribleTransit.Contracts;
using TerribleTransit.Traffic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Traffic on the route: a played game has it, automated runs do not. Not in free driving (the simulation works along a
    /// route) and not on a joining client (the host's traffic is not sent yet).
    /// </summary>
    public sealed partial class DemoGame
    {
        public bool TrafficOn { get => _trafficOn ?? !Unattended; set => _trafficOn = value; }
        bool? _trafficOn;
        public TrafficView Traffic { get; private set; }
        /// <summary>Unset, the time of the shift decides: night shifts are quiet, others normal.</summary>
        public TrafficDensity? TrafficWanted { get; set; }
        public int TrafficHits { get; private set; }
        readonly List<BusContact> _hits = new List<BusContact>();

        bool TrafficShown => TrafficOn && !FreeRoam && !Replica && _city != null;

        void TickTraffic()
        {
            if (!TrafficShown) { if (Traffic != null) DestroyImmediate(Traffic.gameObject); Traffic = null; return; }
            if (!_city.gameObject.activeInHierarchy || OnTitle) return;
            if (Traffic == null)
            {
                Traffic = new GameObject("Traffic").AddComponent<TrafficView>();
                Traffic.transform.SetParent(_city.transform, false);        // goes when the street goes
                Traffic.Init(TownPrefabs, _city, _route, 1 + Mathf.RoundToInt(_route.TotalLengthMeters));
            }
            Traffic.Sim.Density = TrafficWanted ?? (NightShift ? TrafficDensity.Night : TrafficDensity.Normal);
            var layout = CrewWorld.Layout;
            Traffic.Tick(Time.deltaTime, View.BusDistance, BusVisual.position, View.SpeedKph / 3.6f,
                         layout.halfLength * 2f, layout.halfWidth * 2f, Station == StationId.Driver, NightShift);
            _hits.Clear();
            Traffic.Sim.TakeCollisions(_hits);
            foreach (var hit in _hits) OnTrafficHit(hit);
        }

        void OnTrafficHit(in BusContact hit)
        {
            TrafficHits++;
            GlassTrafficHit(hit);
            float severity = Mathf.Clamp01(hit.ClosingSpeed / 10f);
            Notice = _loc.T("traffic.collision"); _noticeFor = NoticeSeconds;
            Audio.Play(GameSound.Bump, AudioActionIds.EventResult(false));
            Suspension.PitchRate += 10f * severity;
            Suspension.RollRate += 6f * severity * (hit.Zone == BusZone.Left ? 1f : -1f);
            // by zone and pane, so that where it was hit decides what stops working
            if (BreakdownsOn) TrafficBodyHit(hit);
        }

        // where along the bus the vehicle is, as shares of the half width and half length
        void TrafficBodyHit(in BusContact hit)
        {
            float u = 0f, w = 0f;
            foreach (var v in Traffic.Sim.Vehicles)
                if (v.Id == hit.VehicleId)
                {
                    var at = BusVisual.InverseTransformPoint(RouteScenery.Point(_route, v.S, v.X, 0f, out _));
                    u = at.x / CrewWorld.Layout.halfWidth; w = at.z / CrewWorld.Layout.halfLength;
                    break;
                }
            BodyTrafficHit(hit, u, w);
        }
    }
}
