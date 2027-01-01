using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Free driving in the demo scene (host and offline): the bus goes anywhere the city allows, stops are places served from
    /// any side in any order, the route is a recommendation shown by the arrow and the minimap, and the bus can always be put
    /// back on the road. A generated line (DR-0029) serves its stops in order. A client shows the same arrow and minimap from
    /// what the host sends.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>On for a played game; automated runs ask for it, like the other live systems. Takes effect with the next bus.</summary>
        public bool FreeRoam { get; set; }
        /// <summary>The bus on the road now drives freely.</summary>
        public bool Roaming => !Replica && Bus != null && Bus.Controller.Bus.FreeRoaming;
        public RoamWorld RoamWorld { get; private set; }
        public FreeRoamHud RoamHud { get; private set; }
        /// <summary>Real metres driven (free driving), else the metres along the route.</summary>
        public float DrivenMetres => Roaming ? Bus.Controller.Bus.OdometerM : BusDistance;

        /// <summary>The bus's half length is the drawn body's; this is the city bus's half width.</summary>
        public const float BusHalfWidthM = 1.275f, TerminusWarnM = 40f;
        GameObject _roamStreet;
        string _roamRoute;
        float _progress;
        int _seenReturns, _seenAutoReturns;
        bool _warnedTerminus;
        GameObject _markers;

        float RoamHalfWidthM => OwnBody != null ? CrewWorld.Layout.halfWidth + 0.095f : BusHalfWidthM;

        // the drivable world of the current street; a client needs it too, to predict a free-driving bus
        void EnsureRoamWorld()
        {
            string route = OnScenario ? Scenario.Planned.Hash : "";
            if (RoamWorld != null && _roamStreet == _street && _roamRoute == route) return;
            var road = new List<(float X, float Z)>();
            foreach (var p in CityWorld.RouteLine(new TerribleTransit.Routes.RouteSource("roam", _roads[_road]))) road.Add(((float)p.X, (float)p.Z));
            // the shelters of a generated line's stops are solid too
            var sites = _city == null || !OnScenario ? _city?.Sites : _city.Sites.Concat(Scenario.Stops.Where(s => s.Shelter).Select(s => s.Site)).ToList();
            RoamWorld = _city != null ? FreeRoamCity.Build(_city.Plan, road, stops: sites, details: _city.Details) : FreeRoamCity.Street(road);
            _roamStreet = _street; _roamRoute = route;
            if (RoamHud != null) { Destroy(RoamHud.gameObject); RoamHud = null; }
        }

        void NewRoam()
        {
            _progress = 0f; _seenReturns = _seenAutoReturns = 0; _warnedTerminus = false;
            _markers = null;                       // they belonged to the old bus world
            _roamSpots = null;
            BuildScenarioStops();
            Shift.InOrder = OnScenario;
            if (!FreeRoam && !OnScenario)
            {
                if (RoamHud != null) RoamHud.Show(false);
                if (Replica && _netNight) MakeMarkers(StopPoints());      // a resync built the world again
                return;
            }
            var spots = StopPoints();
            if (!Replica)
            {
                EnsureRoamWorld();
                var bus = Bus.Controller.Bus;
                bus.Sequential = OnScenario;
                bus.EnableFreeRoam(RoamWorld, CrewWorld.Layout.halfLength, RoamHalfWidthM);
                Bus.SyncPose();
                Shift.StopSpots = spots;
            }
            else EnsureRoamWorld();
            _roamSpots = spots;

            if (RoamHud == null)
            {
                RoamHud = FreeRoamHud.Create(_loc, RoamWorld, _city != null ? _city.Plan : null, transform);
                ApplyScaleToHudCanvas(RoamHud.Canvas);
            }
            RoamHud.SetLine(_route);
            RoamHud.Say(null, null, null);
            MakeMarkers(spots);
        }

        Float3[] StopPoints()
        {
            var spots = new Float3[_stopDistances.Count];
            for (int i = 0; i < spots.Length; i++) spots[i] = PointAt(_stopDistances[i]);
            return spots;
        }

        Float3 PointAt(float distance)
        {
            for (int c = 0; c < _route.ChunkCount; c++)
            {
                float length = _route.GetChunk(c).Value.LengthMeters;
                if (distance <= length || c == _route.ChunkCount - 1) return _route.Sample(c, Mathf.Clamp01(distance / length)).Position;
                distance -= length;
            }
            return Float3.Zero;
        }

        // a gold diamond over every stop still open
        void MakeMarkers(IReadOnlyList<Float3> spots)
        {
            _markers = new GameObject("StopMarkers"); _markers.transform.SetParent(_world.transform, false);
            var gold = new MaterialPropertyBlock(); gold.SetColor("_BaseColor", new Color(1f, 0.72f, 0.1f));
            if (_diamond == null) _diamond = Diamond(0.55f, 0.6f, 1.2f);
            foreach (var p in spots)
            {
                var mark = new GameObject("StopMarker", typeof(MeshFilter), typeof(MeshRenderer));
                mark.transform.SetParent(_markers.transform, false);
                mark.transform.position = new Vector3(p.X, p.Y + 6f, p.Z);
                mark.GetComponent<MeshFilter>().sharedMesh = _diamond;
                var drawn = mark.GetComponent<MeshRenderer>(); drawn.sharedMaterial = RoadMaterial; drawn.SetPropertyBlock(gold);
                drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static Mesh _diamond;

        // a pointed marker, longer below than above, with flat faces
        static Mesh Diamond(float radius, float above, float below)
        {
            var ring = new[] { new Vector3(radius, 0f, 0f), new Vector3(0f, 0f, radius), new Vector3(-radius, 0f, 0f), new Vector3(0f, 0f, -radius) };
            var points = new Vector3[24]; var order = new int[24];
            for (int i = 0, n = 0; i < 4; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % 4];
                points[n++] = Vector3.up * above; points[n++] = b; points[n++] = a;
                points[n++] = Vector3.down * below; points[n++] = a; points[n++] = b;
            }
            for (int i = 0; i < order.Length; i++) order[i] = i;
            var mesh = new Mesh { name = "stop_marker", vertices = points, triangles = order };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        // every physics step, before the shift: what the autopilot passes, and how far along the line the shift is
        void TickRoam()
        {
            if (!Roaming) return;
            var bus = Bus.Controller.Bus;
            TickScenario(bus);
            // off the road the nearest point of the line leaps about as the bus rolls: only driving along it passes a stop
            Shift.AutoAtM = Bus.Controller.PlayerSteering || !bus.OnRoad ? float.NaN : bus.RouteDistanceM;
            // progress never goes back (a client reads a falling distance as a new leg)
            if (bus.OnRoad) _progress = Mathf.Max(_progress, bus.RouteDistanceM);
            if (Shift.DockedStop >= 0 && Shift.Served(Shift.DockedStop)) _progress = Mathf.Max(_progress, Shift.StopDistance(Shift.DockedStop));
            if (bus.Returns != _seenReturns)
            {
                bool byItself = bus.AutoReturns != _seenAutoReturns;
                _seenReturns = bus.Returns; _seenAutoReturns = bus.AutoReturns;
                Announce(byItself ? "hud.free.auto_returned" : "hud.free.returned");
                Bus.SyncPose(); SnapBusVisuals();
            }
            WarnAtTerminus();
        }

        void WarnAtTerminus()
        {
            int last = Shift.StopCount - 1;
            if (Shift.InOrder || Shift.Night != null || Shift.Finished || Shift.Served(last)) return;
            int open = Shift.StopCount - Shift.DoneCount - 1;
            var p = Bus.Controller.Bus.Position; var s = Shift.StopSpots[last];
            float d = Mathf.Sqrt((p.X - s.X) * (p.X - s.X) + (p.Z - s.Z) * (p.Z - s.Z));
            if (d > TerminusWarnM * 1.5f) _warnedTerminus = false;
            if (open <= 0 || d > TerminusWarnM || _warnedTerminus) return;
            _warnedTerminus = true;
            Notice = string.Format(_loc.T("hud.free.last_stop"), open); _noticeFor = RecoveryNoticeSeconds;
        }

        // a jump of the bus is not a movement: nothing eases across it or is thrown by it
        void SnapBusVisuals()
        {
            _curPos = _prevPos = Bus.transform.position; _curRot = _prevRot = Bus.transform.rotation;
            BusVisual.SetPositionAndRotation(_curPos, _curRot);
            _lastForward = Bus.transform.forward; _seenForward = Bus.transform.forward; _seenPos = _curPos; _seenVLat = 0f; _seenYawRate = 0f; _yawRate = 0f;
            Crowd?.Physics?.Snap(Bus.transform.position, Bus.transform.rotation);
            ResetRiderMotion();
        }

        /// <summary>The "back to the road" action: host and offline at once; a client at the wheel asks the host.</summary>
        public void ReturnToRoad()
        {
            if (Replica) { if (Station == StationId.Driver) Link?.Send(CrewCommand.BackToRoad); return; }
            if (!Roaming || LevelOver) return;
            Bus.Controller.Bus.BackToRoad();
        }

        // a client's ask: only whoever holds the wheel may move the bus
        public void ReturnToRoadFor(PlayerId player)
        {
            if (NetActionStation(player) == StationId.Driver) ReturnToRoad();
        }

        // what the arrow, the route panel and a client's HUD point at
        void FillRoamView()
        {
            if (!Roaming) return;
            var bus = Bus.Controller.Bus;
            int target = Shift.TargetStop(bus.Position);
            View.NextStop = target;
            View.NextStopWaiting = target >= 0 ? Shift.Waiting(target).Count : 0;
            View.NextStopDistance = target < 0 ? 0f : Vector2.Distance(new Vector2(bus.Position.X, bus.Position.Z), new Vector2(Shift.StopSpots[target].X, Shift.StopSpots[target].Z));
        }

        // client: the host says which stops are served, so both screens mark the same ones (by day and at night)
        void UpdateClientMarkers()
        {
            if (!Replica || _markers == null || View.AwaitingHost || View.ServedStops.Length == 0) return;
            for (int i = 0; i < _markers.transform.childCount; i++) _markers.transform.GetChild(i).gameObject.SetActive(MarkedFromView(View, i));
        }

        const float KeysUnderKph = 3f;

        void UpdateRoamHud()
        {
            UpdateClientMarkers();
            if (RoamHud == null) return;
            bool roaming = Roaming;
            // a client draws the same from what the host has sent
            bool following = Replica && _roamSpots != null && !View.AwaitingHost;
            bool show = (roaming || following) && !OnTitle && (Menu == null || !Menu.Open) && !Shift.Finished && !LevelOver;
            RoamHud.Show(show);
            if (roaming && _markers != null)
                for (int i = 0; i < Shift.StopCount && i < _markers.transform.childCount; i++)
                    _markers.transform.GetChild(i).gameObject.SetActive(!Shift.Served(i));
            // reversing and going back to the road are for a bus that stands or has left it: while driving along, the two lines
            // would only cover the road
            bool keysUseful = View.SpeedKph < KeysUnderKph || (roaming && !Bus.Controller.Bus.OnRoad);
            if (TidyHud && !DetailsShown) keysUseful = roaming && !Bus.Controller.Bus.OnRoad;      // the start hint and the key help say how to reverse
            RoamHud.KeysShown = keysUseful && !(TidyHud && (StartHintShown || ShiftHud.HelpShown));
            if (!show) return;
            UpdateGuide();
            RoamHud.Render(_roamSpots, View, BusVisual, Camera);
        }
    }
}
