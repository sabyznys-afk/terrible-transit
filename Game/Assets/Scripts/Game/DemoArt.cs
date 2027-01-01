using System.Collections.Generic;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>The city bus model as the demo shows it: roof taken off so the passengers can be seen, doors that fold open.</summary>
    public sealed class DemoBusArt
    {
        sealed class Leaf { public Transform Part; public Quaternion Rest; public float Swing; }
        sealed class Wheel { public Transform Part; public Quaternion Rest; public string Name; }
        readonly List<Wheel> _wheels = new List<Wheel>();
        readonly List<Wheel> _steered = new List<Wheel>();
        readonly List<Renderer> _tailLamps = new List<Renderer>(), _headLamps = new List<Renderer>();
        readonly HashSet<Renderer> _leftLamps = new HashSet<Renderer>();
        readonly MaterialPropertyBlock _lampBlock = new MaterialPropertyBlock();
        float _rolled, _brake, _steerDeg;
        /// <summary>Front-wheel angle now, degrees (positive: to the right).</summary>
        public float SteerAngle => _steerDeg;
        /// <summary>Brake-light strength 0..1 as drawn.</summary>
        public float BrakeLight => _brake;
        /// <summary>B06: broken lights, head and tail lamps stay dark.</summary>
        public bool LightsOut;
        /// <summary>Crash damage to the electrics: the lamps stutter.</summary>
        public bool LightsFlicker;
        /// <summary>Reduced Motion: faulty lamps stay dim instead of stuttering.</summary>
        public bool SteadyLamps;
        /// <summary>Wheelbase used to turn the route's yaw rate into a front-wheel angle (assumed from the 14.5 m model).</summary>
        public const float Wheelbase = 7.4f, MaxSteer = 32f;
        /// <summary>Tyre radius used to turn the wheels with the ground speed (assumed, not read from the model).</summary>
        public const float WheelRadius = 0.5f;
        /// <summary>This bus's own axle distance and tyre radius; the constants above are the city bus's.</summary>
        public float WheelbaseM = Wheelbase, RadiusM = WheelRadius;
        public int WheelCount => _wheels.Count;
        readonly List<Wheel> _steeringWheel = new List<Wheel>();
        float _wheelDeg;
        /// <summary>Steering wheel turned per degree of front-wheel angle (assumed ratio of a bus box, not measured).</summary>
        public const float SteerRatio = 14f, MaxWheelDeg = 450f;
        /// <summary>The art's steering wheel normal in bus-local space, pointing at the driver: the wheel is tilted 35 degrees about X (see Art/WN/Bus/manifest.json).</summary>
        public static readonly Vector3 WheelAxis = new Vector3(0f, Mathf.Sin(35f * Mathf.Deg2Rad), -Mathf.Cos(35f * Mathf.Deg2Rad));
        /// <summary>The steering wheel part of the bus art (hub pivot), or null when the art has none.</summary>
        public Transform SteeringWheel => _steeringWheel.Count > 0 ? _steeringWheel[0].Part : null;
        /// <summary>How far the steering wheel is turned now, degrees (positive: clockwise as the driver sees it, to the right).</summary>
        public float WheelTurn => _wheelDeg;
        /// <summary>Total angle the wheels have turned, degrees.</summary>
        public float WheelAngle => _rolled * Mathf.Rad2Deg;
        readonly List<Leaf> _leaves = new List<Leaf>();
        float _open;

        public Transform Root { get; }
        Transform _luggage; readonly List<Renderer> _bags = new List<Renderer>(), _straps = new List<Renderer>();
        public int LuggageShown { get; private set; }
        static readonly Color Case = new Color32(0x05, 0x75, 0x7F, 255), Loose = new Color32(0xD8, 0x5A, 0x30, 255), Strap = new Color32(0xFA, 0xA6, 0x14, 255);

        /// <summary>One case per piece of luggage on the rack: strapped ones carry an amber belt, loose ones are red and askew.</summary>
        public void SetLuggage(int items, int unstrapped, float rackZ, float deckY, Material material, float x = -0.78f, float step = 0.55f)
        {
            if (_luggage == null)
            {
                _luggage = new GameObject("Luggage").transform; _luggage.SetParent(Root, false);
            }
            int shown = Mathf.Clamp(items, 0, 10);
            while (_bags.Count < shown)
            {
                int i = _bags.Count;
                var bag = Box(_luggage, new Vector3(x, deckY + 0.34f + (i / 5) * 0.34f, rackZ - 1.1f + (i % 5) * step), new Vector3(0.5f, 0.3f, Mathf.Min(0.42f, step - 0.04f)), material);
                var belt = Box(bag.transform, Vector3.zero, new Vector3(1.04f, 1.06f, 0.18f), material);
                _bags.Add(bag); _straps.Add(belt);
            }
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < _bags.Count; i++)
            {
                bool on = i < shown, loose = i >= shown - unstrapped;
                _bags[i].gameObject.SetActive(on);
                if (!on) continue;
                block.SetColor("_BaseColor", loose ? Loose : Case); _bags[i].SetPropertyBlock(block);
                _bags[i].transform.localRotation = Quaternion.Euler(0f, loose ? 14f : 0f, loose ? 6f : 0f);
                _straps[i].enabled = !loose; block.SetColor("_BaseColor", Strap); _straps[i].SetPropertyBlock(block);
            }
            LuggageShown = shown;
        }

        readonly List<Renderer> _floorBags = new List<Renderer>();
        /// <summary>One suitcase per bag lying in, carried through or flying across the cabin.</summary>
        public void SetFloorBags(IReadOnlyList<LooseBags.Bag> bags, float floorY, Material material, float time)
        {
            while (_floorBags.Count < bags.Count) _floorBags.Add(Suitcase(Root, material));
            for (int i = 0; i < _floorBags.Count; i++)
            {
                bool on = i < bags.Count; _floorBags[i].gameObject.SetActive(on); if (!on) continue;
                var b = bags[i];
                // the colour goes with the bag's own number, so it is the same on every screen
                if (_bagColour.Count <= i) _bagColour.Add(-1);
                int colour = Mathf.Abs(b.Id) % Luggage.Length;
                if (_bagColour[i] != colour) { _bagColour[i] = colour; Paint(_floorBags[i], Luggage[colour]); }
                _floorBags[i].transform.localPosition = new Vector3(b.X, floorY + b.Y, b.Z);
                _floorBags[i].transform.localRotation = Quaternion.Euler(b.Airborne ? time * 540f : 0f, 20f * i, b.Airborne ? time * 300f : 0f);
            }
        }

        static readonly Color[] Luggage = { new Color32(0x05, 0x75, 0x7F, 255), new Color32(0x8E, 0x2F, 0x3C, 255), new Color32(0x2D, 0x3E, 0x66, 255),
                                            new Color32(0xB9, 0x6A, 0x22, 255), new Color32(0x5E, 0x6B, 0x3A, 255) };
        static readonly Color Trim = new Color32(0x24, 0x26, 0x2B, 255);
        readonly List<int> _bagColour = new List<int>();
        static Mesh _caseMesh, _strapMesh, _gripMesh;

        // 0.50 x 0.30 x 0.36 m about its centre, the size the walking rules assume, with a handle on top
        static Renderer Suitcase(Transform parent, Material material)
        {
            if (_caseMesh == null) _caseMesh = Bevelled(new Vector3(0.50f, 0.30f, 0.36f), 0.055f);
            if (_strapMesh == null) _strapMesh = Bevelled(new Vector3(0.045f, 0.312f, 0.372f), 0.012f);
            if (_gripMesh == null) _gripMesh = Bevelled(new Vector3(1f, 1f, 1f), 0.18f);
            var body = Piece(parent, "floor_bag", _caseMesh, material, Vector3.zero, Vector3.one);
            Piece(body.transform, "strap", _strapMesh, material, new Vector3(-0.13f, 0f, 0f), Vector3.one);
            Piece(body.transform, "strap", _strapMesh, material, new Vector3(0.13f, 0f, 0f), Vector3.one);
            Piece(body.transform, "handle", _gripMesh, material, new Vector3(0f, 0.192f, 0f), new Vector3(0.19f, 0.028f, 0.042f));
            Piece(body.transform, "handle", _gripMesh, material, new Vector3(-0.078f, 0.165f, 0f), new Vector3(0.028f, 0.040f, 0.036f));
            Piece(body.transform, "handle", _gripMesh, material, new Vector3(0.078f, 0.165f, 0f), new Vector3(0.028f, 0.040f, 0.036f));
            var block = new MaterialPropertyBlock();
            foreach (var r in body.GetComponentsInChildren<Renderer>())
                if (r.name != "floor_bag") { block.SetColor("_BaseColor", r.name == "strap" ? Strap : Trim); r.SetPropertyBlock(block); }
            return body;
        }

        static void Paint(Renderer r, Color colour) { var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", colour); r.SetPropertyBlock(block); }

        static Renderer Piece(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 scale)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(parent, false); g.transform.localPosition = position; g.transform.localScale = scale;
            g.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.GetComponent<MeshRenderer>(); if (material != null) r.sharedMaterial = material;
            return r;
        }

        // a box with its edges and corners cut flat
        static Mesh Bevelled(Vector3 size, float bevel)
        {
            Vector3 h = size * 0.5f;
            var points = new List<Vector3>(); var order = new List<int>();
            // the three points of a corner: one on each of the faces that meet there (axis 0 x, 1 y, 2 z)
            Vector3 At(int sx, int sy, int sz, int axis) => new Vector3(sx * (axis == 0 ? h.x : h.x - bevel), sy * (axis == 1 ? h.y : h.y - bevel), sz * (axis == 2 ? h.z : h.z - bevel));
            void Face(params Vector3[] p)
            {
                Vector3 centre = Vector3.zero; foreach (var v in p) centre += v;
                if (Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), centre) < 0f) System.Array.Reverse(p);       // convex and centred: outward is away from the middle
                int first = points.Count; points.AddRange(p);
                for (int i = 2; i < p.Length; i++) { order.Add(first); order.Add(first + i - 1); order.Add(first + i); }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Face(At(s, -1, -1, 0), At(s, 1, -1, 0), At(s, 1, 1, 0), At(s, -1, 1, 0));
                Face(At(-1, s, -1, 1), At(1, s, -1, 1), At(1, s, 1, 1), At(-1, s, 1, 1));
                Face(At(-1, -1, s, 2), At(1, -1, s, 2), At(1, 1, s, 2), At(-1, 1, s, 2));
            }
            for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                {
                    Face(At(a, b, -1, 0), At(a, b, 1, 0), At(a, b, 1, 1), At(a, b, -1, 1));
                    Face(At(a, -1, b, 0), At(a, 1, b, 0), At(a, 1, b, 2), At(a, -1, b, 2));
                    Face(At(-1, a, b, 1), At(1, a, b, 1), At(1, a, b, 2), At(-1, a, b, 2));
                    for (int c = -1; c <= 1; c += 2) Face(At(a, b, c, 0), At(a, b, c, 1), At(a, b, c, 2));
                }
            var mesh = new Mesh { name = "bevelled_box", vertices = points.ToArray(), triangles = order.ToArray() };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
        Renderer _bay;
        /// <summary>The luggage bay painted on the floor (a greybox plate, not art).</summary>
        public void SetStowBay(LooseBags bags, float floorY, Material material)
        {
            if (_bay != null) return;
            _bay = Box(Root, new Vector3((bags.BayMinX + bags.BayMaxX) * 0.5f, floorY + 0.006f, (bags.BayBackZ + bags.BayFrontZ) * 0.5f),
                new Vector3(Mathf.Max(0.3f, bags.BayMaxX - bags.BayMinX), 0.012f, LooseBags.BayLengthM), material);
            _bay.name = "stow_bay"; _bay.SetPropertyBlock(StrapBlock());
        }
        static MaterialPropertyBlock StrapBlock() { var p = new MaterialPropertyBlock(); p.SetColor("_BaseColor", Strap); return p; }

        static Renderer Box(Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = "case";
            var c = g.GetComponent<Collider>(); Object.DestroyImmediate(c);      // at once: a collider that lives to the end of the frame can jolt the bus body
            g.transform.SetParent(parent, false); g.transform.localPosition = position; g.transform.localScale = size;
            var r = g.GetComponent<Renderer>(); if (material != null) r.sharedMaterial = material;
            return r;
        }
        /// <summary>0 closed, 1 fully open.</summary>
        public float Open => _open;

        // the project's own bus models call the wheel after the station that holds it; the older proof model calls it what it is
        static bool IsSteeringWheel(string name) => name == "control_Driver" || name.StartsWith("control_Driver_LOD")
                                                    || name == "steering_wheel" || name.StartsWith("steering_wheel_LOD");

        public DemoBusArt(GameObject prefab, Transform parent)
        {
            Root = RouteScenery.Spawn(prefab, Vector3.zero, Quaternion.identity, parent).transform; Root.name = "BusVisual";
            // the roof is always on (owner's rule); only the model's own roof bags are hidden, those are ours to place
            foreach (var r in Root.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("roof_bag_")) r.enabled = false;
            foreach (var t in Root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("wheel_") && (t.name.EndsWith("_tyre") || t.name.EndsWith("_rim")))
                {
                    var wheel = new Wheel { Part = t, Rest = Quaternion.Inverse(Root.rotation) * t.rotation, Name = t.name };
                    _wheels.Add(wheel);
                    if (t.name.StartsWith("wheel_f")) _steered.Add(wheel);          // fl and fr steer
                }
            foreach (var t in Root.GetComponentsInChildren<Transform>(true))
                if (IsSteeringWheel(t.name))
                    _steeringWheel.Add(new Wheel { Part = t, Rest = Quaternion.Inverse(Root.rotation) * t.rotation });
            foreach (var r in Root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "tail_light_left" || r.name == "tail_light_right") _tailLamps.Add(r);
                else if (r.name == "headlight_left" || r.name == "headlight_right") _headLamps.Add(r);
                if (r.name == "tail_light_left" || r.name == "headlight_left") _leftLamps.Add(r);
            }
            foreach (var t in Root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("door_") && t.name.Contains("_leaf_"))
                    _leaves.Add(new Leaf { Part = t, Rest = Quaternion.Inverse(Root.rotation) * t.rotation, Swing = t.name.Contains("_leaf_a") ? 90f : -90f });
            Signals = new BusSignals(Root);
            Damage = new BusDamageView(Root);
            // only the second city bus has a blank instrument screen; the others have their own dashboards
            if (prefab.name.StartsWith("TT_CityBus14R2")) Dash = DashReadout.Create(Root);
        }

        /// <summary>Indicator lamps and wipers.</summary>
        public BusSignals Signals { get; }

        /// <summary>The front-wheel angle the driving model has, degrees, when this machine has one: the wheels and the steering wheel
        /// then answer the driver even while the bus stands. Null: worked out from how the bus turns (a replica).</summary>
        public float? WheelAngleDeg { get; set; }

        /// <summary>The front-wheel angle shown now, degrees, positive to the right.</summary>
        public float SteerShownDeg => _steerDeg;

        /// <summary>The damage models of this bus (hidden until its health drops); fed from the game's bus health every frame.</summary>
        public BusDamageView Damage { get; }

        /// <summary>The speed on the instrument screen, or null on a bus whose model has no blank screen for it.</summary>
        public DashReadout Dash { get; }

        /// <summary>Roll the wheels about their axles (the bus's lateral axis) with the ground speed.</summary>
        public void Roll(float speedMps, float dt)
        {
            _rolled = Mathf.Repeat(_rolled + speedMps / RadiusM * dt, Mathf.PI * 2f);
            foreach (var w in _wheels)
            {
                var steer = _steered.Contains(w) ? Quaternion.Euler(0f, _steerDeg, 0f) : Quaternion.identity;
                var lean = Quaternion.AngleAxis(Damage.WheelTilt(w.Name), Vector3.forward);       // a bent wheel leans as it turns
                w.Part.rotation = Root.rotation * lean * steer * Quaternion.AngleAxis(_rolled * Mathf.Rad2Deg, Vector3.right) * w.Rest;
            }
        }

        /// <summary>
        /// Front wheels follow the route's turn (Ackermann: angle = atan(wheelbase x yaw rate / speed)), brake lights come on with the braking
        /// the riders feel, and head and tail lamps glow as the light fades. Presentation of the real motion, changes no gameplay.
        /// </summary>
        public void Alive(float speedMps, float yawRate, float longAccel, float night, float dt)
        {
            float target = speedMps > 0.5f ? Mathf.Clamp(Mathf.Atan(WheelbaseM * yawRate / speedMps) * Mathf.Rad2Deg, -MaxSteer, MaxSteer) : 0f;
            if (WheelAngleDeg.HasValue) target = Mathf.Clamp(WheelAngleDeg.Value, -MaxSteer, MaxSteer);
            _steerDeg = Mathf.MoveTowards(_steerDeg, target, 140f * dt);
            _wheelDeg = Mathf.MoveTowards(_wheelDeg, Mathf.Clamp(_steerDeg * SteerRatio, -MaxWheelDeg, MaxWheelDeg), 900f * dt);
            foreach (var w in _steeringWheel) w.Part.rotation = Root.rotation * Quaternion.AngleAxis(_wheelDeg, WheelAxis) * w.Rest;
            float braking = Mathf.Clamp01((-longAccel - 0.4f) / 1.2f);
            _brake = Mathf.MoveTowards(_brake, braking, dt * 8f);
            float tail = 0.5f + 1.6f * night + 3.2f * _brake;                       // above 1 reads as a glowing material in the Toybox shader
            float head = 1.05f + 2.6f * night;
            if (LightsFlicker && SteadyLamps) { tail *= 0.5f; head *= 0.5f; }
            if (LightsOut || LightsFlicker && !SteadyLamps && Mathf.PerlinNoise(Time.time * 11f, 0.5f) < 0.38f) tail = head = 0f;
            Damage.SetNight(night);
            var tailColour = new Color(1f, 0.07f, 0.05f) * tail; tailColour.a = 1f;
            var headColour = new Color(1f, 0.93f, 0.75f) * head; headColour.a = 1f;
            bool Smashed(Renderer r, BusZone left, BusZone right) => Damage.DrawnLevel(_leftLamps.Contains(r) ? left : right) >= 3;      // a smashed lamp is dark
            foreach (var r in _tailLamps)
            {
                _lampBlock.SetColor("_EmissionColor", Smashed(r, BusZone.TailLampLeft, BusZone.TailLampRight) ? Color.black : tailColour);
                r.SetPropertyBlock(_lampBlock);
            }
            foreach (var r in _headLamps)
            {
                _lampBlock.SetColor("_EmissionColor", Smashed(r, BusZone.HeadlampLeft, BusZone.HeadlampRight) ? Color.black : headColour);
                r.SetPropertyBlock(_lampBlock);
            }
        }

        public void SetDoors(bool open, float dt)
        {
            _open = Mathf.MoveTowards(_open, open ? 1f : 0f, dt * 1.5f);
            foreach (var l in _leaves) l.Part.rotation = Root.rotation * Quaternion.Euler(0f, l.Swing * _open, 0f) * l.Rest;
        }
    }

    /// <summary>One passenger model; the jacket colour tells people apart and turns red when they are upset.</summary>
    public sealed class DemoFigure
    {
        static readonly Color[] Calm = { new Color(0.95f, 0.55f, 0.12f), new Color(0.12f, 0.62f, 0.60f), new Color(0.22f, 0.40f, 0.80f), new Color(0.35f, 0.62f, 0.25f), new Color(0.55f, 0.35f, 0.72f), new Color(0.85f, 0.80f, 0.72f) };
        static readonly Color Upset = new Color(0.90f, 0.06f, 0.06f);

        readonly List<KeyValuePair<Renderer, int>> _jacket = new List<KeyValuePair<Renderer, int>>();
        readonly Color _calm;
        bool? _angry;

        public Transform Root { get; }

        public DemoFigure(GameObject prefab, int id, Transform parent)
        {
            var g = RouteScenery.Spawn(prefab, Vector3.zero, Quaternion.identity, parent); g.name = "Passenger" + id; Root = g.transform;
            _calm = Calm[Mathf.Abs(id) % Calm.Length];
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].name.StartsWith("jacket")) _jacket.Add(new KeyValuePair<Renderer, int>(r, i));
            }
            var animator = g.GetComponent<Animator>(); if (animator != null) animator.SetBool("Walking", false);   // nobody walks yet: no path to walk on
        }

        public Color Jacket => _angry == true ? Upset : _calm;

        public void SetAngry(bool angry)
        {
            if (_angry == angry) return;
            _angry = angry;
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", Jacket);
            foreach (var j in _jacket) j.Key.SetPropertyBlock(block, j.Value);
        }
    }
}
