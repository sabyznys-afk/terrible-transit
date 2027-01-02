using System.Collections.Generic;
using TerribleTransit.Audio;
using TerribleTransit.Contracts;
using TerribleTransit.Levels;
using TerribleTransit.Traffic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Traffic on the city's streets: a played game has it, automated runs do not. It drives the whole road network and reacts
    /// to the bus wherever it stands. The host (or the offline game) simulates it; a joining client draws what the host sends.
    /// </summary>
    public sealed partial class DemoGame
    {
        public bool TrafficOn { get => _trafficOn ?? !Unattended; set => _trafficOn = value; }
        bool? _trafficOn;
        public TrafficView Traffic { get; private set; }
        /// <summary>Unset, the time of day decides: night shifts are quiet, a level goes by its clock, free play is normal.</summary>
        public TrafficDensity? TrafficWanted { get; set; }
        public int TrafficHits { get; private set; }
        readonly List<BusContact> _hits = new List<BusContact>();

        bool TrafficShown => TrafficOn && _city != null && _city.Plan != null;
        bool _trafficReplica;

        void TickTraffic()
        {
            if (Traffic != null && (!TrafficShown || _trafficReplica != Replica)) { DestroyImmediate(Traffic.gameObject); Traffic = null; }
            if (!TrafficShown || !_city.gameObject.activeInHierarchy || OnTitle) return;
            if (Traffic == null)
            {
                Traffic = new GameObject("Traffic").AddComponent<TrafficView>();
                Traffic.transform.SetParent(_city.transform, false);        // goes when the street goes
                Traffic.Init(TownPrefabs, _city, 1 + Mathf.RoundToInt(_route.TotalLengthMeters));
                _trafficReplica = Replica;
                Traffic.Sim.Spawning = !_trafficReplica;
            }
            if (Replica) { Traffic.TickReplica(Time.deltaTime, BusVisual.position, NightRoads); return; }
            Traffic.Sim.Density = TrafficWanted ?? DensityNow();
            var layout = CrewWorld.Layout;
            // anybody at the wheel, this player or a crew mate, can steer round what is ahead
            Traffic.Tick(Time.deltaTime, BusVisual.position, BusVisual.forward, Bus.Controller.Bus.SignedSpeedMps,
                         layout.halfLength * 2f, layout.halfWidth * 2f, !Cockpit.Operator.IsNone, NightRoads);
            _hits.Clear();
            Traffic.Sim.TakeCollisions(_hits);
            foreach (var hit in _hits) OnTrafficHit(hit);
        }

        // the night line has a night shift's traffic
        bool NightRoads => NightShift || FixedLine != null && FixedLine.Night;

        TrafficDensity DensityNow()
        {
            if (NightRoads) return TrafficDensity.Night;
            int level = ActiveLevel;
            if (level <= 0) return TrafficDensity.Normal;
            float clock = Timetable.StartSecFor(LevelTable.Get(level).Sky) + (Run != null ? Run.ElapsedSec : 0f);
            return Densities.ForHour(clock / 3600f % 24f);
        }

        /// <summary>Host, for the joining clients (NetExtras.Traffic); null when there is nothing to tell.</summary>
        public byte[] EncodeTraffic() => Replica || Traffic == null ? null : Traffic.Encode();

        /// <summary>Client: the host's vehicles.</summary>
        public bool OnNetTraffic(byte[] body) => Replica && Traffic != null && TrafficWire.TryApply(body, Traffic.Sim);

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
                    var at = BusVisual.InverseTransformPoint(Traffic.Pose(v, out _));
                    u = at.x / CrewWorld.Layout.halfWidth; w = at.z / CrewWorld.Layout.halfLength;
                    break;
                }
            BodyTrafficHit(hit, u, w);
        }
    }
}
