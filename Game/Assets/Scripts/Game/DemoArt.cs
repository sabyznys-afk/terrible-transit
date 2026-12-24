using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>The city bus model as the demo shows it: roof taken off so the passengers can be seen, doors that fold open.</summary>
    public sealed class DemoBusArt
    {
        sealed class Leaf { public Transform Part; public Quaternion Rest; public float Swing; }
        sealed class Wheel { public Transform Part; public Quaternion Rest; }
        readonly List<Wheel> _wheels = new List<Wheel>();
        readonly List<Wheel> _steered = new List<Wheel>();
        readonly List<Renderer> _tailLamps = new List<Renderer>(), _headLamps = new List<Renderer>();
        readonly MaterialPropertyBlock _lampBlock = new MaterialPropertyBlock();
        float _rolled, _brake, _steerDeg;
        /// <summary>Front-wheel angle now, degrees (positive: to the right).</summary>
        public float SteerAngle => _steerDeg;
        /// <summary>Brake-light strength 0..1 as drawn.</summary>
        public float BrakeLight => _brake;
        /// <summary>B06: broken lights, head and tail lamps stay dark.</summary>
        public bool LightsOut;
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
        readonly List<Renderer> _lid = new List<Renderer>();
        /// <summary>Cut away: the roof is taken off so the inside can be seen from outside.</summary>
        public void SetCutaway(bool cutaway)
        {
            Cutaway = cutaway;
            foreach (var r in _lid) r.enabled = !cutaway && !r.name.StartsWith("roof_bag_");     // the bags are ours to place
            if (_luggage != null) _luggage.gameObject.SetActive(!cutaway);
        }
        public bool Cutaway { get; private set; }

        Transform _luggage; readonly List<Renderer> _bags = new List<Renderer>(), _straps = new List<Renderer>();
        public int LuggageShown { get; private set; }
        static readonly Color Case = new Color32(0x05, 0x75, 0x7F, 255), Loose = new Color32(0xD8, 0x5A, 0x30, 255), Strap = new Color32(0xFA, 0xA6, 0x14, 255);

        /// <summary>One case per piece of luggage on the rack: strapped ones carry an amber belt, loose ones are red and askew.</summary>
        public void SetLuggage(int items, int unstrapped, float rackZ, float deckY, Material material, float x = -0.78f, float step = 0.55f)
        {
            if (_luggage == null)
            {
                _luggage = new GameObject("Luggage").transform; _luggage.SetParent(Root, false); _luggage.gameObject.SetActive(!Cutaway);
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
        /// <summary>One case per bag lying in, carried through or flying across the cabin (placeholder boxes, not final art).</summary>
        public void SetFloorBags(IReadOnlyList<LooseBags.Bag> bags, float floorY, Material material, float time)
        {
            while (_floorBags.Count < bags.Count)
            {
                var r = Box(Root, Vector3.zero, new Vector3(0.5f, 0.3f, 0.36f), material); r.name = "floor_bag";
                var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", Case); r.SetPropertyBlock(block);
                Box(r.transform, Vector3.zero, new Vector3(1.04f, 1.06f, 0.18f), material).SetPropertyBlock(StrapBlock());
                _floorBags.Add(r);
            }
            for (int i = 0; i < _floorBags.Count; i++)
            {
                bool on = i < bags.Count; _floorBags[i].gameObject.SetActive(on); if (!on) continue;
                var b = bags[i];
                _floorBags[i].transform.localPosition = new Vector3(b.X, floorY + b.Y, b.Z);
                _floorBags[i].transform.localRotation = Quaternion.Euler(b.Airborne ? time * 540f : 0f, 20f * i, b.Airborne ? time * 300f : 0f);
            }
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

        public DemoBusArt(GameObject prefab, Transform parent)
        {
            Root = RouteScenery.Spawn(prefab, Vector3.zero, Quaternion.identity, parent).transform; Root.name = "BusVisual";
            foreach (var r in Root.GetComponentsInChildren<Renderer>(true))
                if ((r.name.StartsWith("roof_") && !r.name.StartsWith("roof_access_ladder")) || r.name.StartsWith("body_upper") || r.name.StartsWith("interior_lining") || r.name.StartsWith("ceiling_")
                    || r.name.StartsWith("destination_sign_front") || r.name.StartsWith("route_number_rear"))      // signs would float
                    { _lid.Add(r); r.enabled = false; }
            foreach (var t in Root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("wheel_") && (t.name.EndsWith("_tyre") || t.name.EndsWith("_rim")))
                {
                    var wheel = new Wheel { Part = t, Rest = Quaternion.Inverse(Root.rotation) * t.rotation };
                    _wheels.Add(wheel);
                    if (t.name.StartsWith("wheel_f")) _steered.Add(wheel);          // fl and fr steer
                }
            foreach (var t in Root.GetComponentsInChildren<Transform>(true))
                if (t.name == "steering_wheel" || t.name.StartsWith("steering_wheel_LOD"))
                    _steeringWheel.Add(new Wheel { Part = t, Rest = Quaternion.Inverse(Root.rotation) * t.rotation });
            foreach (var r in Root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "tail_light_left" || r.name == "tail_light_right") _tailLamps.Add(r);
                else if (r.name == "headlight_left" || r.name == "headlight_right") _headLamps.Add(r);
            }
            foreach (var t in Root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("door_") && t.name.Contains("_leaf_"))
                    _leaves.Add(new Leaf { Part = t, Rest = Quaternion.Inverse(Root.rotation) * t.rotation, Swing = t.name.Contains("_leaf_a") ? 90f : -90f });
            Damage = new BusDamageView(Root);
        }

        /// <summary>The damage models of this bus (hidden until its health drops); fed from the game's bus health every frame.</summary>
        public BusDamageView Damage { get; }

        /// <summary>Roll the wheels about their axles (the bus's lateral axis) with the ground speed.</summary>
        public void Roll(float speedMps, float dt)
        {
            _rolled = Mathf.Repeat(_rolled + speedMps / RadiusM * dt, Mathf.PI * 2f);
            foreach (var w in _wheels)
            {
                var steer = _steered.Contains(w) ? Quaternion.Euler(0f, _steerDeg, 0f) : Quaternion.identity;
                w.Part.rotation = Root.rotation * steer * Quaternion.AngleAxis(_rolled * Mathf.Rad2Deg, Vector3.right) * w.Rest;
            }
        }

        /// <summary>
        /// Front wheels follow the route's turn (Ackermann: angle = atan(wheelbase x yaw rate / speed)), brake lights come on with the braking
        /// the riders feel, and head and tail lamps glow as the light fades. Presentation of the real motion, changes no gameplay.
        /// </summary>
        public void Alive(float speedMps, float yawRate, float longAccel, float night, float dt)
        {
            float target = speedMps > 0.5f ? Mathf.Clamp(Mathf.Atan(WheelbaseM * yawRate / speedMps) * Mathf.Rad2Deg, -MaxSteer, MaxSteer) : 0f;
            _steerDeg = Mathf.MoveTowards(_steerDeg, target, 140f * dt);
            _wheelDeg = Mathf.MoveTowards(_wheelDeg, Mathf.Clamp(_steerDeg * SteerRatio, -MaxWheelDeg, MaxWheelDeg), 900f * dt);
            foreach (var w in _steeringWheel) w.Part.rotation = Root.rotation * Quaternion.AngleAxis(_wheelDeg, WheelAxis) * w.Rest;
            float braking = Mathf.Clamp01((-longAccel - 0.4f) / 1.2f);
            _brake = Mathf.MoveTowards(_brake, braking, dt * 8f);
            float tail = 0.5f + 1.6f * night + 3.2f * _brake;                       // above 1 reads as a glowing material in the Toybox shader
            float head = 1.05f + 2.6f * night;
            if (LightsOut) tail = head = 0f;
            var tailColour = new Color(1f, 0.07f, 0.05f) * tail; tailColour.a = 1f;
            var headColour = new Color(1f, 0.93f, 0.75f) * head; headColour.a = 1f;
            foreach (var r in _tailLamps) { _lampBlock.SetColor("_EmissionColor", tailColour); r.SetPropertyBlock(_lampBlock); }
            foreach (var r in _headLamps) { _lampBlock.SetColor("_EmissionColor", headColour); r.SetPropertyBlock(_lampBlock); }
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
