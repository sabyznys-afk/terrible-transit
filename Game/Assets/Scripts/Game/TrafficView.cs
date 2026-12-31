using System.Collections.Generic;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Traffic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Draws <see cref="TrafficSim"/> along the route: the vehicles with their lamps, and a signal head on each signal pole.
    /// The vehicles are pictures; contact with the bus is worked out by the simulation, not by physics.
    /// </summary>
    public sealed class TrafficView : MonoBehaviour
    {
        const float SampleM = 2f, ShownBehindM = 90f, ShownAheadM = 200f, WheelRadius = 0.34f, SignalHeadM = 3.9f;

        public TrafficSim Sim { get; private set; }
        public int Shown { get; private set; }

        sealed class Car
        {
            public Transform Root;
            public Renderer[] Brake, Head, Blink, Beacon;
            public VehicleKind Kind;
        }

        struct Signal { public StopLine Line; public Renderer[] Lamps; public int Lit; }

        readonly Dictionary<int, Car> _cars = new Dictionary<int, Car>();
        readonly List<Signal> _signals = new List<Signal>();
        readonly List<Vector3> _line = new List<Vector3>();           // the street's middle, every SampleM
        readonly List<int> _gone = new List<int>();
        readonly Dictionary<int, Material> _materials = new Dictionary<int, Material>();
        readonly HashSet<int> _live = new HashSet<int>();
        GameObject[] _models;
        IRouteSource _route;
        CityWorld _city;
        float _seconds;
        float? _busS;
        // the middle line runs on past both ends of the route, where vehicles come and go
        const float LeadM = 60f;
        // further than this from the street, look along the whole of it
        const float LostM = 12f;

        public void Init(GameObject[] town, CityWorld city, IRouteSource route, int seed)
        {
            _city = city; _route = route;
            var models = new List<GameObject>();
            foreach (var p in town ?? new GameObject[0])
                if (p != null && System.Array.IndexOf(PropProxies.CarModels, p.name) >= 0) models.Add(p);
            models.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            _models = models.ToArray();
            float length = route.TotalLengthMeters;
            for (float d = -LeadM; d <= length + LeadM + SampleM; d += SampleM) _line.Add(RouteScenery.Point(route, d, 0f, 0f, out _));
            Sim = new TrafficSim(length, seed);
            BuildSignals();
        }

        /// <summary>Where a place is in the route's frame, looking only near <paramref name="nearS"/>.</summary>
        public float Project(Vector3 at, float nearS, float reach, out float s, out float x)
        {
            int from = Mathf.Clamp(Mathf.FloorToInt((nearS - reach + LeadM) / SampleM), 0, _line.Count - 2);
            int to = Mathf.Clamp(Mathf.CeilToInt((nearS + reach + LeadM) / SampleM), from, _line.Count - 2);
            float best = float.MaxValue; s = nearS; x = 0f;
            for (int i = from; i <= to; i++)
            {
                Vector3 a = _line[i], ab = _line[i + 1] - a; ab.y = 0f;
                var ap = at - a; ap.y = 0f;
                float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                var off = ap - ab * t;
                if (off.sqrMagnitude >= best) continue;
                best = off.sqrMagnitude;
                s = (i + t) * SampleM - LeadM;
                var right = Vector3.Cross(Vector3.up, ab.normalized);
                x = Vector3.Dot(off, right);
            }
            return Mathf.Sqrt(best);
        }

        // Where the bus is along the street. A free-driving bus can turn up anywhere, so the whole street is searched when the
        // stretch it was last on has been left, and a far-off place counts only when it is plainly nearer.
        void Locate(Vector3 bus, float busDistance, out float s, out float x)
        {
            float off = Project(bus, _busS ?? busDistance, 30f, out s, out x);
            if (off > LostM)
            {
                float length = _route.TotalLengthMeters;
                if (Project(bus, length * 0.5f, length, out float anyS, out float anyX) < off - 5f) { s = anyS; x = anyX; }
            }
            _busS = s;
        }

        void BuildSignals()
        {
            if (_city == null || _city.Details == null) return;
            var poles = new List<(float s, float x)>();
            var places = new List<(float s, float x, Vector3 at)>();
            float length = _route.TotalLengthMeters;
            foreach (var detail in _city.Details)
            {
                if (detail.Kind != DetailKind.TrafficLight) continue;
                var at = new Vector3((float)detail.At.X, detail.Y, (float)detail.At.Z);
                // search the whole route: the pole does not say where along it it stands
                Project(at, length * 0.5f, length, out float s, out float x);
                if (Mathf.Abs(x) > 7f) continue;            // a side street's own light
                poles.Add((s, x));
                places.Add((s, x, at));
            }
            foreach (var line in SignalPlan.FromPoles(poles))
            {
                Sim.StopLines.Add(line);
                var at = places.Find(p => Mathf.Abs(p.s - line.S) < 0.01f && (p.x >= 0f ? 1 : -1) == line.Direction).at;
                _signals.Add(new Signal { Line = line, Lamps = SignalHead(at, line), Lit = -1 });
            }
        }

        Renderer[] SignalHead(Vector3 pole, in StopLine line)
        {
            RouteScenery.At(_route, line.S, out _, out var forward);
            var facing = -forward * line.Direction;                 // towards the traffic it stops
            var head = new GameObject("TrafficSignal").transform;
            head.SetParent(transform, false);
            head.SetPositionAndRotation(pole + Vector3.up * SignalHeadM, Quaternion.LookRotation(facing));
            Box(head, new Vector3(0f, 0f, 0.12f), new Vector3(0.34f, 0.96f, 0.2f), new Color(0.08f, 0.08f, 0.09f));
            var lamps = new Renderer[3];
            for (int i = 0; i < 3; i++)
                lamps[i] = Box(head, new Vector3(0f, 0.3f - i * 0.3f, 0.235f), new Vector3(0.2f, 0.2f, 0.05f), Color.black);
            return lamps;
        }

        /// <summary>Host and offline: the simulation moves and is drawn. <paramref name="busSpeed"/> is negative rolling back.</summary>
        public void Tick(float dt, float busDistance, Vector3 busPosition, Vector3 busForward, float busSpeed, float busLength,
                         float busWidth, bool canAvoid, bool night)
        {
            _seconds += dt;
            Locate(busPosition, busDistance, out float s, out float x);
            float yaw = Heading(s, busForward);
            Sim.Step(dt, new TrafficBus
            {
                S = s, X = x, Speed = busSpeed * Mathf.Cos(yaw), Yaw = yaw, Length = busLength, Width = busWidth, CanAvoid = canAvoid
            });
            Draw(s, Mathf.Cos(yaw), night);
        }

        // the bus's heading against the street's, radians, to the right positive
        float Heading(float s, Vector3 busForward)
        {
            RouteScenery.At(_route, s, out _, out var street);
            return Vector3.SignedAngle(new Vector3(street.x, 0f, street.z), new Vector3(busForward.x, 0f, busForward.z), Vector3.up) * Mathf.Deg2Rad;
        }

        /// <summary>A joining client: what the host last sent rolls on and is drawn.</summary>
        public void TickReplica(float dt, float busDistance, Vector3 busPosition, Vector3 busForward, bool night)
        {
            _seconds += dt;
            Sim.Coast(dt);
            Locate(busPosition, busDistance, out float s, out _);
            Draw(s, Mathf.Cos(Heading(s, busForward)), night);
        }

        /// <summary>The host's message for the joining clients; null when there is nothing and was nothing to clear.</summary>
        public byte[] Encode()
        {
            bool any = Sim.Vehicles.Count > 0;
            if (!any && !_sent) return null;
            _sent = any;
            return TrafficWire.Encode(Sim, _busS ?? 0f);
        }
        bool _sent;

        // facing: under zero the bus looks back down the street, and "ahead" is the other way
        void Draw(float s, float facingAlong, bool night)
        {
            _live.Clear();
            Shown = 0;
            foreach (var v in Sim.Vehicles)
            {
                _live.Add(v.Id);
                if (!_cars.TryGetValue(v.Id, out var car)) _cars[v.Id] = car = Make(v);
                float ahead = (v.S - s) * (facingAlong < -0.3f ? -1f : 1f);
                bool shown = ahead > -ShownBehindM && ahead < ShownAheadM;
                if (car.Root.gameObject.activeSelf != shown) car.Root.gameObject.SetActive(shown);
                if (!shown) continue;
                Shown++;
                var at = RouteScenery.Point(_route, v.S, v.X, 0f, out var facing);
                at.y = _city != null ? _city.Ground.Height(at.x, at.z) : 0f;
                if (v.Direction < 0) facing *= Quaternion.Euler(0f, 180f, 0f);
                car.Root.SetPositionAndRotation(at, facing);
                Lamps(v, car, night);
            }
            _gone.Clear();
            foreach (var pair in _cars) if (!_live.Contains(pair.Key)) _gone.Add(pair.Key);
            foreach (int id in _gone) { Destroy(_cars[id].Root.gameObject); _cars.Remove(id); }

            for (int i = 0; i < _signals.Count; i++)
            {
                var signal = _signals[i];
                int lit = (int)(SignalPlan.At(signal.Line.Junction, Sim.Seconds) == SignalColour.Red ? 0
                                : SignalPlan.At(signal.Line.Junction, Sim.Seconds) == SignalColour.Amber ? 1 : 2);
                if (lit == signal.Lit) continue;
                signal.Lit = lit; _signals[i] = signal;
                signal.Lamps[0].sharedMaterial = Paint(lit == 0 ? new Color(1f, 0.12f, 0.08f) : new Color(0.22f, 0.04f, 0.03f), lit == 0 ? 3f : 0f);
                signal.Lamps[1].sharedMaterial = Paint(lit == 1 ? new Color(1f, 0.65f, 0.05f) : new Color(0.22f, 0.15f, 0.02f), lit == 1 ? 3f : 0f);
                signal.Lamps[2].sharedMaterial = Paint(lit == 2 ? new Color(0.1f, 1f, 0.35f) : new Color(0.02f, 0.2f, 0.08f), lit == 2 ? 3f : 0f);
            }
        }

        void Lamps(Vehicle v, Car car, bool night)
        {
            bool blink = Mathf.Repeat(_seconds, 0.8f) < 0.4f;
            Set(car.Brake, v.Braking ? Paint(new Color(1f, 0.08f, 0.05f), 3f) : Paint(new Color(0.35f, 0.03f, 0.02f), night ? 0.8f : 0f));
            Set(car.Head, night ? Paint(new Color(1f, 0.95f, 0.8f), 2.5f) : Paint(new Color(0.85f, 0.87f, 0.9f), 0f));
            bool indicating = v.Crashed || v.Overtaking;
            Set(car.Blink, indicating && blink ? Paint(new Color(1f, 0.6f, 0.05f), 3f) : Paint(new Color(0.45f, 0.26f, 0.04f), 0f));
            Set(car.Beacon, car.Kind == VehicleKind.Emergency && blink ? Paint(new Color(0.15f, 0.35f, 1f), 3f) : Paint(new Color(0.9f, 0.6f, 0.1f), 0f));
        }

        static void Set(Renderer[] renderers, Material material)
        {
            foreach (var r in renderers) if (r.sharedMaterial != material) r.sharedMaterial = material;
        }

        Material Paint(Color colour, float glow = 0f)
        {
            var c32 = (Color32)colour;
            int key = (c32.r << 24) | (c32.g << 16) | (c32.b << 8) | Mathf.Clamp((int)(glow * 10f), 0, 255);
            if (_materials.TryGetValue(key, out var m)) return m;
            m = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial.shader) { color = colour, hideFlags = HideFlags.HideAndDontSave };
            if (glow > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", colour * glow); }
            _materials[key] = m;
            return m;
        }

        Renderer Box(Transform parent, Vector3 at, Vector3 size, Color colour) => Part(PrimitiveType.Cube, parent, at, size, Quaternion.identity, colour);

        Renderer Part(PrimitiveType shape, Transform parent, Vector3 at, Vector3 size, Quaternion turn, Color colour)
        {
            var go = GameObject.CreatePrimitive(shape);
            var collider = go.GetComponent<Collider>();
            if (collider != null) DestroyImmediate(collider);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localRotation = turn; go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Paint(colour);
            return r;
        }

        static readonly Color[] Paints =
        {
            new Color(0.75f, 0.14f, 0.12f), new Color(0.12f, 0.25f, 0.55f), new Color(0.86f, 0.87f, 0.88f), new Color(0.12f, 0.13f, 0.15f),
            new Color(0.55f, 0.58f, 0.6f), new Color(0.1f, 0.4f, 0.3f), new Color(0.9f, 0.65f, 0.1f)
        };
        static readonly Color Glass = new Color(0.12f, 0.17f, 0.22f), Tyre = new Color(0.05f, 0.05f, 0.055f);

        // Our own vehicles from boxes and wheels, to the simulation's sizes; small cars use the town's car models when there.
        Car Make(Vehicle v)
        {
            var root = new GameObject("Traffic_" + v.Kind).transform;
            root.SetParent(transform, false);
            var spec = v.Spec;
            float l = spec.Length, w = spec.Width, h = spec.Height;
            var paint = Paints[(v.Id * 5 + 3) % Paints.Length];
            var car = new Car { Root = root, Kind = v.Kind };
            bool model = _models.Length > 0 && (v.Kind == VehicleKind.SmallCar || v.Kind == VehicleKind.Sedan);
            if (model)
            {
                var body = RouteScenery.Spawn(_models[v.Id % Mathf.Min(3, _models.Length)], Vector3.zero, Quaternion.identity, root);
                body.transform.localPosition = Vector3.zero;
            }
            else
            {
                float floor = 0.36f;
                if (v.Kind == VehicleKind.Truck || v.Kind == VehicleKind.Delivery || v.Kind == VehicleKind.Service)
                {
                    float cab = v.Kind == VehicleKind.Truck ? 2.3f : 1.9f;
                    var load = v.Kind == VehicleKind.Service ? new Color(0.95f, 0.55f, 0.05f) : new Color(0.88f, 0.87f, 0.82f);
                    Box(root, new Vector3(0f, floor + (h - floor) * 0.36f, (l - cab) * 0.5f), new Vector3(w, (h - floor) * 0.72f, cab), paint);
                    Box(root, new Vector3(0f, floor + (h - floor) * 0.56f, l * 0.5f - 0.03f), new Vector3(w * 0.88f, (h - floor) * 0.28f, 0.05f), Glass);
                    Box(root, new Vector3(0f, floor + (h - floor) * 0.5f, -cab * 0.5f - 0.05f), new Vector3(w, h - floor, l - cab - 0.1f), load);
                }
                else
                {
                    bool tall = v.Kind == VehicleKind.Van || v.Kind == VehicleKind.Emergency;
                    float belt = floor + (h - floor) * (tall ? 0.45f : 0.52f);
                    float cabinLength = l * (tall ? 0.78f : v.Kind == VehicleKind.Suv ? 0.6f : 0.52f);
                    float cabinZ = tall ? -l * 0.09f : -l * 0.08f;
                    var colour = v.Kind == VehicleKind.Emergency ? new Color(0.92f, 0.93f, 0.9f) : paint;
                    Box(root, new Vector3(0f, (floor + belt) * 0.5f, 0f), new Vector3(w, belt - floor, l), colour);
                    Box(root, new Vector3(0f, (belt + h) * 0.5f, cabinZ), new Vector3(w * 0.94f, h - belt, cabinLength), Glass);
                    Box(root, new Vector3(0f, h, cabinZ), new Vector3(w * 0.96f, 0.08f, cabinLength * 0.94f), colour);
                    if (v.Kind == VehicleKind.Emergency) Box(root, new Vector3(0f, belt + 0.05f, 0f), new Vector3(w + 0.02f, 0.18f, l + 0.02f), new Color(0.8f, 0.1f, 0.08f));
                }
                foreach (float z in new[] { l * 0.5f - 0.85f, -l * 0.5f + 0.9f })
                    foreach (float x in new[] { -w * 0.5f + 0.1f, w * 0.5f - 0.1f })
                        Part(PrimitiveType.Cylinder, root, new Vector3(x, WheelRadius, z), new Vector3(WheelRadius * 2f, 0.14f, WheelRadius * 2f),
                             Quaternion.Euler(0f, 0f, 90f), Tyre);
            }
            // lamps sit just proud of the ends, on the models too
            float y = model ? 0.68f : 0.66f, half = w * 0.5f - 0.24f, end = l * 0.5f + 0.02f;
            car.Brake = new[] { Box(root, new Vector3(-half, y, -end), new Vector3(0.28f, 0.14f, 0.05f), Color.red),
                                Box(root, new Vector3(half, y, -end), new Vector3(0.28f, 0.14f, 0.05f), Color.red) };
            car.Head = new[] { Box(root, new Vector3(-half, y, end), new Vector3(0.28f, 0.14f, 0.05f), Color.white),
                               Box(root, new Vector3(half, y, end), new Vector3(0.28f, 0.14f, 0.05f), Color.white) };
            // the indicators on the side it pulls out to (its left) and on the other for a wreck's hazards
            car.Blink = new[] { Box(root, new Vector3(-half - 0.18f, y, -end), new Vector3(0.1f, 0.12f, 0.05f), Color.yellow),
                                Box(root, new Vector3(-half - 0.18f, y, end), new Vector3(0.1f, 0.12f, 0.05f), Color.yellow) };
            car.Beacon = v.Kind == VehicleKind.Emergency || v.Kind == VehicleKind.Service
                ? new[] { Box(root, new Vector3(0f, h + 0.12f, l * 0.2f), new Vector3(0.9f, 0.14f, 0.3f), Color.yellow) }
                : new Renderer[0];
            // lamps a few centimetres proud of a body cast no shadow anyone can see, but cost a draw in every shadow cascade
            foreach (var lamps in new[] { car.Brake, car.Head, car.Blink })
                foreach (var lamp in lamps) lamp.shadowCastingMode = ShadowCastingMode.Off;
            return car;
        }

        void OnDestroy()
        {
            foreach (var m in _materials.Values) if (m != null) Destroy(m);
        }
    }
}
