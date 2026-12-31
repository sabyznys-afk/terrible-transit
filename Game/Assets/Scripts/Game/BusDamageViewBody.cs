using System;
using System.Collections.Generic;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// What was struck, drawn where it was struck: cracked glass, dents, scratches, broken lamps, a hanging bumper, a knocked
    /// mirror, a swung-open engine lid, leaning wheels and a warning lamp on the dash. The pieces are flat meshes made at run time
    /// and laid on the model; bumpers, mirrors and lids are the model's own parts moved. Picture only: no gameplay reads it.
    /// </summary>
    public sealed partial class BusDamageView
    {
        public const string BodyPrefix = "bodydamage_";

        static readonly Color Ink = new Color(0.06f, 0.05f, 0.08f), Slate = new Color(0.17f, 0.20f, 0.24f), Bare = new Color(0.74f, 0.77f, 0.80f),
            Crack = new Color(0.90f, 0.96f, 1f, 0.55f), White = new Color(0.88f, 0.95f, 0.98f), Amber = new Color(0.98f, 0.62f, 0.10f), Smoke = new Color(0.30f, 0.29f, 0.31f), Warn = new Color(1f, 0.10f, 0.06f);

        // the model's own parts that crashes move
        sealed class Moved { public Transform Part; public Vector3 Position; public Quaternion Rotation; }
        readonly Dictionary<string, List<Moved>> _moved = new Dictionary<string, List<Moved>>();
        static readonly string[] Movable =
        {
            "bumper_front", "bumper_rear", "mirror_left", "mirror_right", "front_grille", "rear_engine_grille",
            "door_front_leaf_a", "door_front_leaf_b", "door_middle_leaf_a", "door_middle_leaf_b"
        };

        Transform _root;
        readonly int[] _level = new int[BusBodyDamage.ZoneCount];
        readonly List<GameObject>[] _built = new List<GameObject>[BusBodyDamage.ZoneCount];
        readonly List<GameObject> _dash = new List<GameObject>();
        readonly List<Transform> _puffs = new List<Transform>();
        Renderer _warningLamp;
        Material _material, _glow, _fracture;
        MaterialPropertyBlock _block;
        int _dashState;
        float _sagSide = 1f, _rearSagSide = -1f;

        // the outline of the bus: half width and half length of the skin, the floor's lift above the city bus's, the doors
        float _w = 1.275f, _l = 7.25f, _lift;
        float _doorFront = 6.15f, _doorMiddle = 1.3f, _doorHalf = 0.65f;

        /// <summary>The size of the bus this art belongs to; without a call it is the city bus.</summary>
        public void Fit(BusLayout shape)
        {
            if (shape == null) return;
            _w = shape.halfWidth + 0.095f; _l = shape.halfLength + 0.14f; _lift = shape.floorY - 0.38f;
            if (shape.doors != null && shape.doors.Length > 0) { _doorFront = shape.doors[0].z; _doorHalf = shape.doors[0].width / 2f; }
            if (shape.doors != null && shape.doors.Length > 1) _doorMiddle = shape.doors[1].z;
        }

        void Remember(Transform root)
        {
            _root = root;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string name = BaseName(t.name);
                if (Array.IndexOf(Movable, name) < 0) continue;
                if (!_moved.TryGetValue(name, out var list)) _moved[name] = list = new List<Moved>();
                list.Add(new Moved { Part = t, Position = t.localPosition, Rotation = t.localRotation });
            }
        }

        /// <summary>The level of damage being drawn on a zone.</summary>
        public int DrawnLevel(BusZone zone) => _level[(int)zone];
        /// <summary>How many damage meshes are on the bus now.</summary>
        public int BodyPieceCount { get { int n = 0; foreach (var list in _built) if (list != null) n += list.Count; return n; } }

        /// <summary>Draws the body damage; call every frame, it builds only what has changed.</summary>
        public void ShowBody(BusBodyDamage body, Material material)
        {
            if (_root == null || body == null || material == null) return;
            _material = material;
            bool changed = false;
            for (int i = 0; i < BusBodyDamage.ZoneCount; i++) changed |= body.Level((BusZone)i) != _level[i];
            if (changed)
            {
                // the side that drops is chosen when the bumper comes loose, and stays
                if (_level[(int)BusZone.FrontBumper] < 2) _sagSide = body.FrontSide;
                if (_level[(int)BusZone.RearBumper] < 2) _rearSagSide = body.Points(BusZone.TailLampRight) > body.Points(BusZone.TailLampLeft) ? 1f : -1f;

                var held = Hold();                       // everything is laid on the parts as the model has them
                for (int i = 0; i < BusBodyDamage.ZoneCount; i++)
                {
                    int level = body.Level((BusZone)i);
                    if (level == _level[i]) continue;
                    _level[i] = level;
                    Clear(i);
                    if (level > 0) Build((BusZone)i, level);
                }
                Release(held);
                Pose();
                Apply(_wreck.State);
                Dash();
            }
            Animate();
        }

        /// <summary>Before this bus art is thrown away: the meshes made at run time are not freed with its objects.</summary>
        public void DropBody()
        {
            for (int i = 0; i < _level.Length; i++) { Clear(i); _level[i] = 0; }
            foreach (var go in _dash) Bin(go);
            _dash.Clear(); _warningLamp = null; _dashState = 0;
            if (_glow != null) UnityEngine.Object.DestroyImmediate(_glow);
            if (_fracture != null) UnityEngine.Object.DestroyImmediate(_fracture);
            _glow = null; _fracture = null;
        }

        /// <summary>Cracks are unlit, so that they read from inside the cabin; at night they are turned down.</summary>
        public void SetNight(float night)
        {
            if (_fracture == null) return;
            float k = 1f - 0.65f * Mathf.Clamp01(night);
            _fracture.color = new Color(k, k, k, 1f);
        }

        // see-through, drawn after the glass, both faces
        Material Fracture()
        {
            if (_fracture == null) _fracture = new Material(Shader.Find("Sprites/Default")) { name = "bodydamage_fracture", renderQueue = 3010 };
            return _fracture;
        }

        /// <summary>How far a wheel leans out of true, degrees about the bus's long axis; 0 for a sound one. Names as wheel_fl_tyre.</summary>
        public float WheelTilt(string wheel)
        {
            if (wheel == null || wheel.Length < 8 || !wheel.StartsWith("wheel_", StringComparison.Ordinal)) return 0f;
            bool front = wheel[6] == 'f', left = wheel[7] == 'l';
            var zone = front ? (left ? BusZone.WheelFrontLeft : BusZone.WheelFrontRight) : (left ? BusZone.WheelRearLeft : BusZone.WheelRearRight);
            int level = _level[(int)zone];
            float degrees = level >= 3 ? 14f : level == 2 ? 7f : 0f;
            return left ? degrees : -degrees;         // the top of the wheel leans out
        }

        /// <summary>How a knocked mirror has swung: a turn about a pivot, in the bus's frame. The driver's mirror glass follows it.</summary>
        public int MirrorKnock(int side, out Vector3 pivot, out Quaternion turn)
        {
            float s = side == 0 ? -1f : 1f;
            int level = _level[(int)(side == 0 ? BusZone.MirrorLeft : BusZone.MirrorRight)];
            pivot = new Vector3(s * (_w - 0.085f), 2.62f + _lift, _l - 0.30f);
            turn = level >= 3 ? Quaternion.Euler(55f, s * 25f, 0f) : level == 2 ? Quaternion.Euler(8f, s * 32f, 0f) : Quaternion.identity;
            return level;
        }

        // a bumper the crash itself has moved is the model's own, not the all-over damage state's replacement
        bool BodyOwns(string part) => part == "bumper_front" ? _level[(int)BusZone.FrontBumper] >= 2
            : part == "bumper_rear" && _level[(int)BusZone.RearBumper] >= 2;

        // ------------------------------------------------------------ the model's parts

        List<(Transform part, Vector3 position, Quaternion rotation)> Hold()
        {
            var held = new List<(Transform, Vector3, Quaternion)>();
            foreach (var list in _moved.Values)
                foreach (var m in list)
                {
                    if (m.Part == null) continue;
                    held.Add((m.Part, m.Part.localPosition, m.Part.localRotation));
                    m.Part.localPosition = m.Position; m.Part.localRotation = m.Rotation;
                }
            return held;
        }

        static void Release(List<(Transform part, Vector3 position, Quaternion rotation)> held)
        {
            foreach (var h in held) { h.part.localPosition = h.position; h.part.localRotation = h.rotation; }
        }

        void Pose()
        {
            int front = _level[(int)BusZone.FrontBumper];
            // hung from the end that held: the other end is down by the road
            Swing("bumper_front", new Vector3(-_sagSide * (_w - 0.25f), 0.60f, _l), Quaternion.Euler(0f, 0f, front >= 3 ? -_sagSide * 11f : front == 2 ? -_sagSide * 3.5f : 0f),
                front >= 3 ? new Vector3(0f, 0f, 0.07f) : Vector3.zero);
            int rear = _level[(int)BusZone.RearBumper];
            Swing("bumper_rear", new Vector3(-_rearSagSide * (_w - 0.25f), 0.60f, -_l), Quaternion.Euler(0f, 0f, rear >= 3 ? -_rearSagSide * 11f : rear == 2 ? -_rearSagSide * 3.5f : 0f),
                rear >= 3 ? new Vector3(0f, 0f, -0.07f) : Vector3.zero);
            for (int side = 0; side < 2; side++)
            {
                MirrorKnock(side, out var pivot, out var turn);
                Swing(side == 0 ? "mirror_left" : "mirror_right", pivot, turn, Vector3.zero);
            }
            bool nose = _level[(int)BusZone.FrontPanel] >= 3;
            Swing("front_grille", new Vector3(-_sagSide * 0.45f, 0.90f, _l), Quaternion.Euler(0f, 0f, nose ? -_sagSide * 16f : 0f),
                nose ? new Vector3(0f, -0.05f, 0.05f) : Vector3.zero);
            // the engine lid swings out from its top edge
            Swing("rear_engine_grille", new Vector3(0f, 1.23f, -_l), Quaternion.Euler(_level[(int)BusZone.RearBody] >= 3 ? 38f : 0f, 0f, 0f), Vector3.zero);
        }

        // from where the model has it: turned about a point of the bus, then shifted
        void Swing(string name, Vector3 pivot, Quaternion turn, Vector3 shift)
        {
            if (!_moved.TryGetValue(name, out var list)) return;
            var world = _root.rotation * turn * Quaternion.Inverse(_root.rotation);
            var about = _root.TransformPoint(pivot);
            foreach (var m in list)
            {
                if (m.Part == null) continue;
                m.Part.localPosition = m.Position; m.Part.localRotation = m.Rotation;
                if (turn == Quaternion.identity && shift == Vector3.zero) continue;
                m.Part.SetPositionAndRotation(about + world * (m.Part.position - about) + _root.TransformVector(shift), world * m.Part.rotation);
            }
        }

        Transform PartOf(string name) => _moved.TryGetValue(name, out var list) && list.Count > 0 ? list[0].Part : null;

        // ------------------------------------------------------------ drawing

        /// <summary>A mesh being laid down: every face both ways round, so that it is seen from either side of a glass.</summary>
        sealed class Sheet
        {
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<int> Order = new List<int>();

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int n = Points.Count;
                Points.Add(a); Points.Add(b); Points.Add(c); Points.Add(a); Points.Add(c); Points.Add(b);
                for (int i = 0; i < 6; i++) Order.Add(n + i);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Tri(a, b, c); Tri(a, c, d); }
        }

        /// <summary>A flat place on the bus: u along it, v up it, and a lift off it.</summary>
        readonly struct Wall
        {
            public readonly Vector3 Origin, Right, Up, Out;
            public Wall(Vector3 origin, Vector3 right, Vector3 up, Vector3 outward) { Origin = origin; Right = right; Up = up; Out = outward; }
            public Vector3 At(float u, float v, float lift = 0f) => Origin + Right * u + Up * v + Out * lift;
        }

        Wall Front(float z) => new Wall(new Vector3(0f, 0f, z), Vector3.right, Vector3.up, Vector3.forward);
        Wall Rear(float z) => new Wall(new Vector3(0f, 0f, z), Vector3.right, Vector3.up, Vector3.back);
        // on a side wall u is the bus's z
        Wall Flank(float s, float x) => new Wall(new Vector3(s * x, 0f, 0f), Vector3.forward, Vector3.up, new Vector3(s, 0f, 0f));

        readonly Dictionary<(Color colour, Transform on), Sheet> _sheets = new Dictionary<(Color, Transform), Sheet>();
        System.Random _random;

        Sheet Paint(Color colour, Transform on = null)
        {
            if (!_sheets.TryGetValue((colour, on), out var sheet)) _sheets[(colour, on)] = sheet = new Sheet();
            return sheet;
        }

        float Roll(float from, float to) => from + (to - from) * (float)_random.NextDouble();

        static void Line(Sheet sheet, in Wall w, float u0, float v0, float u1, float v1, float width0, float width1, float lift)
        {
            float du = u1 - u0, dv = v1 - v0, length = Mathf.Sqrt(du * du + dv * dv);
            if (length < 1e-4f) return;
            float su = -dv / length * 0.5f, sv = du / length * 0.5f;
            sheet.Quad(w.At(u0 - su * width0, v0 - sv * width0, lift), w.At(u1 - su * width1, v1 - sv * width1, lift),
                w.At(u1 + su * width1, v1 + sv * width1, lift), w.At(u0 + su * width0, v0 + sv * width0, lift));
        }

        /// <summary>An uneven patch.</summary>
        void Blob(Color colour, in Wall w, float u, float v, float ru, float rv, float lift, Transform on = null, int sides = 9)
        {
            var sheet = Paint(colour, on);
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = 2f * Mathf.PI * i / sides, k = Roll(0.7f, 1.2f);
                ring[i] = w.At(u + Mathf.Cos(a) * ru * k, v + Mathf.Sin(a) * rv * k, lift);
            }
            var middle = w.At(u, v, lift + 0.004f);
            for (int i = 0; i < sides; i++) sheet.Tri(middle, ring[i], ring[(i + 1) % sides]);
        }

        /// <summary>A dent: a dark hollow, bare paint catching the light along its lower edge, creases running out of it.</summary>
        void Dent(in Wall w, float u, float v, float ru, float rv, Transform on = null)
        {
            Blob(Slate, w, u, v, ru, rv, 0.010f, on);
            Blob(Ink, w, u + ru * 0.1f, v + rv * 0.15f, ru * 0.55f, rv * 0.5f, 0.017f, on, 7);
            var bright = Paint(Bare, on);
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * (1.15f + 0.17f * i), b = a + Mathf.PI * 0.17f;
                Line(bright, w, u + Mathf.Cos(a) * ru * 0.9f, v + Mathf.Sin(a) * rv * 0.9f, u + Mathf.Cos(b) * ru * 0.9f, v + Mathf.Sin(b) * rv * 0.9f, 0.028f, 0.02f, 0.022f);
            }
            var dark = Paint(Ink, on);
            for (int i = 0; i < 3; i++)
            {
                float a = Roll(0f, 2f * Mathf.PI);
                Line(dark, w, u + Mathf.Cos(a) * ru * 0.5f, v + Mathf.Sin(a) * rv * 0.5f, u + Mathf.Cos(a) * ru * 1.5f, v + Mathf.Sin(a) * rv * 1.4f, 0.024f, 0.004f, 0.020f);
            }
        }

        void Scratches(in Wall w, float u, float v, float length, int count, Transform on = null)
        {
            var dark = Paint(Ink, on); var bright = Paint(Bare, on);
            for (int i = 0; i < count; i++)
            {
                float len = length * Roll(0.55f, 1f), from = u - len / 2f + Roll(-0.12f, 0.12f), at = v + (i - (count - 1) / 2f) * 0.065f + Roll(-0.02f, 0.02f), rise = Roll(-0.05f, 0.07f);
                Line(dark, w, from, at, from + len, at + rise, 0.036f, 0.006f, 0.006f);
                Line(bright, w, from + 0.04f, at + 0.006f, from + len * 0.85f, at + rise * 0.85f + 0.006f, 0.015f, 0.004f, 0.012f);
            }
        }

        /// <summary>Cracked glass: kinked rays from the point struck and a broken ring across them, held inside a rectangle.</summary>
        void Star(Sheet sheet, in Wall w, float u, float v, float radius, int rays, float width, Rect glass)
        {
            Vector2 Keep(float x, float y) => new Vector2(Mathf.Clamp(x, glass.xMin, glass.xMax), Mathf.Clamp(y, glass.yMin, glass.yMax));
            var mid = new Vector2[rays];
            float turn = Roll(0f, 6f);
            for (int i = 0; i < rays; i++)
            {
                float a = turn + 2f * Mathf.PI * (i + Roll(0f, 0.6f)) / rays, reach = radius * Roll(0.6f, 1.25f), kink = a + Roll(-0.3f, 0.3f);
                var from = Keep(u, v);
                mid[i] = Keep(u + Mathf.Cos(a) * reach * 0.45f, v + Mathf.Sin(a) * reach * 0.45f);
                var tip = Keep(mid[i].x + Mathf.Cos(kink) * reach * 0.55f, mid[i].y + Mathf.Sin(kink) * reach * 0.55f);
                Line(sheet, w, from.x, from.y, mid[i].x, mid[i].y, width * 1.3f, width, 0f);
                Line(sheet, w, mid[i].x, mid[i].y, tip.x, tip.y, width, width * 0.3f, 0f);
                if (i % 3 == 0)
                {
                    var fork = Keep(mid[i].x + Mathf.Cos(a + 0.8f) * reach * 0.35f, mid[i].y + Mathf.Sin(a + 0.8f) * reach * 0.35f);
                    Line(sheet, w, mid[i].x, mid[i].y, fork.x, fork.y, width * 0.8f, width * 0.3f, 0f);
                }
            }
            for (int i = 0; i < rays; i++)
                if (i % 4 != 3) Line(sheet, w, mid[i].x, mid[i].y, mid[(i + 1) % rays].x, mid[(i + 1) % rays].y, width * 0.7f, width * 0.7f, 0f);
        }

        // jagged bits of glass or plastic round a hole
        void Shards(Color colour, in Wall w, float u, float v, float ru, float rv, float lift, Transform on = null)
        {
            var sheet = Paint(colour, on);
            for (int i = 0; i < 8; i++)
            {
                float a = 2f * Mathf.PI * (i + Roll(0f, 0.5f)) / 8f, b = a + Roll(0.25f, 0.55f), in01 = Roll(0.25f, 0.65f);
                sheet.Tri(w.At(u + Mathf.Cos(a) * ru, v + Mathf.Sin(a) * rv, lift), w.At(u + Mathf.Cos(b) * ru, v + Mathf.Sin(b) * rv, lift),
                    w.At(u + Mathf.Cos(a) * ru * in01, v + Mathf.Sin(a) * rv * in01, lift + 0.01f));
            }
        }

        // ------------------------------------------------------------ what each zone looks like

        void Build(BusZone zone, int level)
        {
            _random = new System.Random(7919 * ((int)zone + 1));      // the same damage looks the same every time, on every screen
            _sheets.Clear();
            switch (zone)
            {
                case BusZone.FrontBumper: Bumper(Front(_l + 0.070f), PartOf("bumper_front"), level, _sagSide, Front(_l + 0.015f)); break;
                case BusZone.RearBumper: Bumper(Rear(-_l - 0.070f), PartOf("bumper_rear"), level, _rearSagSide, Rear(-_l - 0.015f)); break;
                case BusZone.FrontPanel: Nose(level); break;
                case BusZone.RearBody: Tail(level); break;
                case BusZone.Windscreen: Screen(level); break;
                case BusZone.HeadlampLeft: Lamp(level, -1f, true); break;
                case BusZone.HeadlampRight: Lamp(level, 1f, true); break;
                case BusZone.TailLampLeft: Lamp(level, -1f, false); break;
                case BusZone.TailLampRight: Lamp(level, 1f, false); break;
                case BusZone.MirrorLeft: Mirror(level, -1f); break;
                case BusZone.MirrorRight: Mirror(level, 1f); break;
                case BusZone.SideLeft: Side(level, -1f); break;
                case BusZone.SideRight: Side(level, 1f); break;
                case BusZone.WindowsLeft: Windows(level, -1f); break;
                case BusZone.WindowsRight: Windows(level, 1f); break;
                case BusZone.DoorFront: Door(level, "door_front_leaf_", _doorFront); break;
                case BusZone.DoorMiddle: Door(level, "door_middle_leaf_", _doorMiddle); break;
                case BusZone.WheelFrontLeft: Arch(level, -1f, true); break;
                case BusZone.WheelFrontRight: Arch(level, 1f, true); break;
                case BusZone.WheelRearLeft: Arch(level, -1f, false); break;
                case BusZone.WheelRearRight: Arch(level, 1f, false); break;
            }
            Lay(zone);
        }

        void Bumper(in Wall face, Transform on, int level, float sag, in Wall body)
        {
            Scratches(face, sag * 0.5f, 0.47f, 1.0f, 3, on);
            if (level >= 2)
            {
                Dent(face, sag * 0.65f, 0.47f, 0.28f, 0.12f, on);
                Dent(face, -sag * 0.25f, 0.45f, 0.20f, 0.09f, on);
                Shards(Bare, face, sag * 0.9f, 0.47f, 0.18f, 0.12f, 0.02f, on);
            }
            if (level >= 3)
            {
                Blob(Ink, face, sag * 0.15f, 0.48f, 0.45f, 0.11f, 0.016f, on);
                Scratches(face, -sag * 0.6f, 0.50f, 0.8f, 3, on);
                Blob(Ink, body, sag * (_w - 0.35f), 0.52f, 0.30f, 0.17f, 0.004f);          // where its mount tore out
                Shards(Bare, body, sag * (_w - 0.35f), 0.52f, 0.34f, 0.2f, 0.012f);
            }
        }

        void Nose(int level)
        {
            var face = Front(_l + 0.016f);
            Scratches(face, _sagSide * 0.25f, 1.01f, 0.9f, 3);
            if (level >= 2)
            {
                Dent(face, _sagSide * 0.42f, 0.99f, 0.33f, 0.12f);
                Dent(face, -_sagSide * 0.30f, 1.02f, 0.22f, 0.08f);
            }
            if (level >= 3)
            {
                // the panel over the grille folded in: a wide dark crumple with ridges across it
                var crumple = Front(_l + 0.036f);
                Blob(Slate, crumple, _sagSide * 0.1f, 0.90f, 0.68f, 0.21f, 0f, null, 13);
                Blob(Ink, crumple, _sagSide * 0.3f, 0.86f, 0.36f, 0.12f, 0.006f);
                var bright = Paint(Bare);
                float u = -0.6f, v = 0.92f;
                for (int i = 0; i < 6; i++)
                {
                    float nu = u + 0.2f, nv = 0.9f + (i % 2 == 0 ? 0.12f : -0.1f) + Roll(-0.03f, 0.03f);
                    Line(bright, crumple, u, v, nu, nv, 0.03f, 0.018f, 0.016f);
                    u = nu; v = nv;
                }
                Dent(crumple, -_sagSide * 0.55f, 0.84f, 0.24f, 0.14f);
            }
        }

        void Tail(int level)
        {
            var face = Rear(-_l - 0.014f);
            Scratches(face, 0.3f, 1.42f + _lift * 0.5f, 0.8f, 3);
            if (level >= 2)
            {
                Dent(face, -0.45f, 1.45f + _lift * 0.5f, 0.32f, 0.20f);
                Dent(face, 0.50f, 1.55f + _lift * 0.5f, 0.25f, 0.16f);
            }
            if (level >= 3)
            {
                Blob(Ink, face, 0f, 0.98f, 0.62f, 0.23f, 0f, null, 12);          // the engine bay behind the open lid
                Dent(face, 0.1f, 1.75f + _lift, 0.45f, 0.24f);
                Shards(Bare, face, 0f, 0.98f, 0.7f, 0.3f, 0.01f);
                for (int i = 0; i < 6; i++)
                {
                    var puff = Puff(0.09f + 0.02f * i);
                    puff.name = BodyPrefix + "smoke";
                    puff.SetParent(_root, false);
                    puff.localPosition = new Vector3(0f, 1.2f, -_l - 0.2f);
                    _puffs.Add(puff);
                    (_built[(int)BusZone.RearBody] ??= new List<GameObject>()).Add(puff.gameObject);
                }
            }
        }

        // fine fracture lines from where it was struck: low and to the passenger side of the driver's view, the road seen through
        void Screen(int level)
        {
            var glass = Front(_l - 0.050f);
            float half = Mathf.Min(0.90f, _w - 0.37f), low = 1.13f + _lift, high = 2.41f + _lift;
            var inside = new Rect(-half, low, half * 2f, high - low);
            var lines = Paint(Crack);
            float u = 0.12f, v = 1.47f + _lift;
            if (level == 1) { Star(lines, glass, u, v, 0.07f, 7, 0.0025f, inside); return; }
            Star(lines, glass, u, v, level >= 3 ? 0.60f : 0.32f, level >= 3 ? 13 : 9, level >= 3 ? 0.0035f : 0.0030f, inside);
            Star(lines, glass, u, v, level >= 3 ? 0.14f : 0.08f, level >= 3 ? 11 : 7, 0.0022f, inside);      // crazed round the point
            if (level < 3) return;
            Star(lines, glass, 0.62f, 1.34f + _lift, 0.22f, 8, 0.0025f, inside);
            // two cracks that have run on to the frame
            Line(lines, glass, u, v, 0.48f, 1.86f + _lift, 0.0040f, 0.0030f, 0f);
            Line(lines, glass, 0.48f, 1.86f + _lift, half, 2.05f + _lift, 0.0030f, 0.0015f, 0f);
            Line(lines, glass, u, v, -0.30f, 1.32f + _lift, 0.0040f, 0.0030f, 0f);
            Line(lines, glass, -0.30f, 1.32f + _lift, -half, 1.24f + _lift, 0.0030f, 0.0015f, 0f);
        }

        void Lamp(int level, float s, bool head)
        {
            float x = head ? s * (_w - 0.495f) : s * (_w - 0.34f), y = head ? 0.83f : 1.05f, ru = head ? 0.27f : 0.10f, rv = head ? 0.13f : 0.30f;
            var face = head ? Front(_l + 0.036f) : Rear(-_l - 0.052f);
            var on = (Transform)null;
            if (level == 1) { Line(Paint(Ink, on), face, x - ru * 0.8f, y - rv * 0.3f, x + ru * 0.8f, y + rv * 0.4f, 0.012f, 0.004f, 0f); return; }
            var glass = new Rect(x - ru, y - rv, ru * 2f, rv * 2f);
            if (level == 2) { Star(Paint(Crack), face, x + s * ru * 0.2f, y, Mathf.Max(ru, rv) * 0.9f, 9, 0.005f, glass); return; }
            Blob(Ink, face, x, y, ru * 0.95f, rv * 0.92f, 0f, on, 11);
            Shards(head ? Bare : Warn, face, x, y, ru, rv, 0.008f, on);
            Star(Paint(Crack), face, x - s * ru * 0.3f, y + rv * 0.2f, Mathf.Max(ru, rv) * 0.7f, 6, 0.004f, glass);
            // the unit hangs out on its wire
            var hang = head ? Front(_l + 0.09f) : Rear(-_l - 0.09f);
            float end = y - (head ? 0.36f : 0.52f);
            Line(Paint(Ink), hang, x, y - rv * 0.3f, x + s * 0.06f, end, 0.022f, 0.022f, 0f);
            Blob(head ? Bare : Warn, hang, x + s * 0.06f, end - 0.05f, 0.075f, 0.065f, 0f);
            Blob(Amber, hang, x + s * 0.06f, end - 0.05f, 0.035f, 0.03f, 0.008f);
        }

        void Mirror(int level, float s)
        {
            var on = PartOf(s < 0f ? "mirror_left" : "mirror_right");
            float x = s * (_w + 0.155f), y = 2.10f + _lift, z = _l + 0.20f;
            var back = Front(z + 0.078f);
            Scratches(back, x, y, 0.14f, 3, on);
            if (level < 2) return;
            var glass = Rear(z - 0.070f);
            var pane = new Rect(x - 0.075f, y - 0.29f, 0.15f, 0.52f);
            Star(Paint(Crack, on), glass, x, y + 0.04f, 0.19f, 9, 0.004f, pane);
            if (level < 3) return;
            Blob(Ink, glass, x, y - 0.02f, 0.066f, 0.14f, 0.004f, on);
            Shards(Bare, glass, x, y - 0.02f, 0.085f, 0.19f, 0.006f, on);
            Dent(back, x, y, 0.08f, 0.17f, on);
        }

        bool ClearOfDoors(float s, float z, float half) =>
            s < 0f || Mathf.Abs(z - _doorFront) > _doorHalf + half && Mathf.Abs(z - _doorMiddle) > _doorHalf + half;

        void Side(int level, float s)
        {
            var wall = Flank(s, _w + 0.014f);
            float y = 0.74f + _lift * 0.5f;
            float[] spots = { -0.28f * _l, 0.02f * _l, 0.30f * _l };
            for (int i = 0; i < spots.Length; i++)
            {
                float z = spots[i];
                if (!ClearOfDoors(s, z, 0.35f)) continue;
                Scratches(wall, z + Roll(-0.2f, 0.2f), y + Roll(-0.1f, 0.1f), 1.3f, level >= 2 ? 4 : 3);
                if (level >= 2 && i != 0) Dent(wall, z, y, 0.45f, 0.24f);
            }
            if (level < 3) return;
            float at = ClearOfDoors(s, spots[1], 0.7f) ? spots[1] : spots[0];
            Blob(Slate, wall, at, y, 0.95f, 0.34f, 0.004f, null, 13);
            Blob(Ink, wall, at + 0.15f, y - 0.04f, 0.55f, 0.19f, 0.012f);
            Shards(Bare, wall, at, y, 1.0f, 0.38f, 0.022f);
            Dent(wall, -0.55f * _l, y, 0.38f, 0.22f);
            // a torn strip of panel standing off the side
            var bare = Paint(Bare);
            bare.Quad(wall.At(at - 0.75f, y + 0.24f, 0.015f), wall.At(at - 0.62f, y + 0.32f, 0.015f), wall.At(at + 0.55f, y - 0.20f, 0.20f), wall.At(at + 0.48f, y - 0.30f, 0.20f));
        }

        void Windows(int level, float s)
        {
            var glass = Flank(s, _w - 0.034f);
            float low = 1.28f + _lift, high = 2.32f + _lift, y = 1.75f + _lift;
            float[] spots = { 0.40f, -0.15f, -0.62f, 0.63f, -0.39f };
            int count = level >= 3 ? 5 : level == 2 ? 3 : 1;
            var lines = Paint(Crack);
            for (int i = 0; i < count; i++)
            {
                float z = spots[i] * _l, v = y + Roll(-0.15f, 0.2f), radius = level >= 3 ? 0.55f : level == 2 ? 0.40f : 0.13f;
                var pane = new Rect(z - 0.6f, low, 1.2f, high - low);
                Star(lines, glass, z, v, radius, level >= 2 ? 10 : 6, level >= 3 ? 0.005f : 0.004f, pane);
                if (level >= 3 && i % 2 == 0) Star(lines, glass, z, v, 0.13f, 9, 0.003f, pane);
            }
        }

        void Door(int level, string leaf, float z)
        {
            var wall = Flank(1f, _w + 0.012f);
            float y = 0.80f + _lift, high = 1.65f + _lift;
            foreach (var (name, side) in new[] { (leaf + "a", 0.5f), (leaf + "b", -0.5f) })
            {
                var on = PartOf(name);
                float u = z + side * _doorHalf;
                Scratches(wall, u, y, _doorHalf * 0.8f, 3, on);
                if (level < 2) continue;
                Dent(wall, u, y - 0.08f, _doorHalf * 0.36f, 0.22f, on);
                var pane = new Rect(u - _doorHalf * 0.4f, high - 0.55f, _doorHalf * 0.8f, 1.0f);
                Star(Paint(Crack, on), wall, u, high, 0.34f, 9, 0.004f, pane);
                if (level >= 3) Star(Paint(Crack, on), wall, u, high, 0.11f, 9, 0.003f, pane);
            }
        }

        void Arch(int level, float s, bool front)
        {
            var wall = Flank(s, _w + 0.018f);
            var axles = new List<float>();
            string side = s < 0f ? "l_tyre" : "r_tyre";
            foreach (var t in _root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (!n.StartsWith("wheel_", StringComparison.Ordinal) || !n.EndsWith(side, StringComparison.Ordinal)) continue;
                if (n.StartsWith("wheel_f", StringComparison.Ordinal) != front) continue;
                axles.Add(_root.InverseTransformPoint(t.position).z);
            }
            if (axles.Count == 0) axles.Add((front ? 0.61f : -0.62f) * _l);
            foreach (float z in axles)
            {
                const float radius = 0.56f, hub = 0.40f;
                var torn = Paint(Ink); var bright = Paint(Bare);
                int pieces = level >= 2 ? 7 : 3;
                for (int i = 0; i < pieces; i++)
                {
                    float a = Mathf.PI * (0.16f + 0.68f * i / pieces), b = a + Mathf.PI * 0.68f / pieces;
                    float ka = Roll(0.94f, 1.12f), kb = Roll(0.94f, 1.12f);
                    Line(torn, wall, z + Mathf.Cos(a) * radius * ka, hub + Mathf.Sin(a) * radius * ka, z + Mathf.Cos(b) * radius * kb, hub + Mathf.Sin(b) * radius * kb, 0.09f, 0.07f, 0f);
                    if (i % 2 == 0) Line(bright, wall, z + Mathf.Cos(a) * radius, hub + Mathf.Sin(a) * radius, z + Mathf.Cos(b) * radius * 1.1f, hub + Mathf.Sin(b) * radius * 1.1f, 0.022f, 0.01f, 0.01f);
                }
                if (level < 2) continue;
                Dent(wall, z - 0.62f, 0.72f, 0.20f, 0.20f);
                if (level >= 3)
                {
                    // the arch trim hanging down over the tyre
                    torn.Quad(wall.At(z - 0.30f, hub + 0.50f, 0.05f), wall.At(z - 0.18f, hub + 0.56f, 0.05f), wall.At(z + 0.50f, hub - 0.05f, 0.16f), wall.At(z + 0.40f, hub - 0.12f, 0.16f));
                    Dent(wall, z + 0.68f, 0.78f, 0.22f, 0.24f);
                }
            }
        }

        // ------------------------------------------------------------ meshes

        void Lay(BusZone zone)
        {
            foreach (var pair in _sheets)
            {
                if (pair.Value.Points.Count == 0) continue;
                var go = MakeMesh(BodyPrefix + zone, pair.Value, pair.Key.colour, pair.Key.colour == Crack ? Fracture() : _material);
                if (pair.Key.on != null) go.transform.SetParent(pair.Key.on, true);
                (_built[(int)zone] ??= new List<GameObject>()).Add(go);
            }
            _sheets.Clear();
        }

        GameObject MakeMesh(string name, Sheet sheet, Color colour, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(_root, false);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(sheet.Points); mesh.SetTriangles(sheet.Order, 0);
            bool fracture = material == _fracture;
            var tint = new Color[sheet.Points.Count]; for (int i = 0; i < tint.Length; i++) tint[i] = fracture ? colour : Color.white;
            mesh.colors = tint;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (fracture) return go;
            _block ??= new MaterialPropertyBlock();
            _block.Clear(); _block.SetColor("_BaseColor", colour); _block.SetColor("_Color", colour);
            r.SetPropertyBlock(_block);
            return go;
        }

        // an eight-sided lump of smoke
        Transform Puff(float r)
        {
            var sheet = new Sheet();
            var ring = new[] { new Vector3(r, 0f, 0f), new Vector3(0f, 0f, r), new Vector3(-r, 0f, 0f), new Vector3(0f, 0f, -r) };
            for (int i = 0; i < 4; i++) { sheet.Tri(Vector3.up * r, ring[i], ring[(i + 1) % 4]); sheet.Tri(Vector3.down * r, ring[i], ring[(i + 1) % 4]); }
            return MakeMesh("puff", sheet, Smoke, _material).transform;
        }

        static void Bin(GameObject go)
        {
            if (go == null) return;
            var filter = go.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null) UnityEngine.Object.DestroyImmediate(filter.sharedMesh);
            UnityEngine.Object.DestroyImmediate(go);
        }

        void Clear(int zone)
        {
            var list = _built[zone];
            if (list == null) return;
            if (zone == (int)BusZone.RearBody) _puffs.Clear();
            foreach (var go in list) Bin(go);
            list.Clear();
        }

        // ------------------------------------------------------------ the dash, seen from the driver's seat

        void Dash()
        {
            bool warn = false;
            for (int i = 0; i < _level.Length; i++) warn |= _level[i] >= 2;
            int smashed = Mathf.Max(_level[(int)BusZone.Windscreen], _level[(int)BusZone.FrontPanel]);
            int state = (warn ? 1 : 0) + (smashed >= 2 ? 2 * smashed : 0);
            if (state == _dashState) return;
            _dashState = state;
            foreach (var go in _dash) Bin(go);
            _dash.Clear(); _warningLamp = null;
            var control = _root.Find("Anchors/Control_Driver");
            if (control == null || !warn) return;
            // the instrument screen, where DashReadout writes the speed
            var lean = Quaternion.Euler(-60f, 0f, 0f);
            var centre = _root.InverseTransformPoint(control.position) + new Vector3(0f, -0.008f, 0.355f) + lean * new Vector3(0f, 0.009f, 0.008f);
            var screen = new Wall(centre, lean * Vector3.right, lean * Vector3.forward, lean * Vector3.up);
            if (smashed >= 2)
            {
                _random = new System.Random(31);
                var lines = new Sheet();
                Star(lines, new Wall(screen.At(0f, 0f, 0.006f), screen.Right, screen.Up, screen.Out), 0.035f, 0.02f, smashed >= 3 ? 0.11f : 0.07f, smashed >= 3 ? 9 : 6, 0.0014f,
                    new Rect(-0.088f, -0.071f, 0.176f, 0.142f));
                _dash.Add(MakeMesh(BodyPrefix + "dash_crack", lines, Crack, Fracture()));
            }
            var lamp = new Sheet();
            lamp.Tri(screen.At(-0.050f, 0.095f, 0.045f), screen.At(0f, 0.180f, 0.045f), screen.At(0.050f, 0.095f, 0.045f));
            var sign = MakeMesh(BodyPrefix + "dash_warning", lamp, Warn, Glow());
            _warningLamp = sign.GetComponent<MeshRenderer>();
            _dash.Add(sign);
            var mark = new Sheet();
            mark.Quad(screen.At(-0.006f, 0.122f, 0.047f), screen.At(-0.008f, 0.155f, 0.047f), screen.At(0.008f, 0.155f, 0.047f), screen.At(0.006f, 0.122f, 0.047f));
            mark.Quad(screen.At(-0.007f, 0.102f, 0.047f), screen.At(-0.007f, 0.115f, 0.047f), screen.At(0.007f, 0.115f, 0.047f), screen.At(0.007f, 0.102f, 0.047f));
            _dash.Add(MakeMesh(BodyPrefix + "dash_mark", mark, White, _material));
        }

        // the bus's own glowing material in plain white, so that the lamp shines like the other screens
        Material Glow()
        {
            if (_glow != null) return _glow;
            foreach (var r in _root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (_glow == null && m != null && m.name.Contains("glow"))
                    {
                        _glow = new Material(m) { name = "dash_warning" };
                        _glow.SetTexture("_BaseMap", Texture2D.whiteTexture); _glow.SetTexture("_EmissionMap", Texture2D.whiteTexture);
                    }
            return _glow != null ? _glow : _material;
        }

        void Animate()
        {
            float t = Time.time;
            if (_warningLamp != null)
            {
                bool on = Mathf.Repeat(t, 0.9f) < 0.55f;
                var colour = on ? Warn : Warn * 0.22f; colour.a = 1f;
                _block ??= new MaterialPropertyBlock();
                _block.Clear(); _block.SetColor("_BaseColor", colour); _block.SetColor("_Color", colour); _block.SetColor("_EmissionColor", on ? Warn * 1.6f : Color.black);
                _warningLamp.SetPropertyBlock(_block);
            }
            for (int i = 0; i < _puffs.Count; i++)
            {
                if (_puffs[i] == null) continue;
                float k = Mathf.Repeat(t * 0.45f + (float)i / _puffs.Count, 1f);
                _puffs[i].localPosition = new Vector3(Mathf.Sin(i * 2.3f + k * 3f) * (0.15f + 0.3f * k), 1.15f + 2.4f * k, -_l - 0.18f - 0.6f * k);
                _puffs[i].localScale = Vector3.one * Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 0.9f + 0.08f)) * (0.7f + 1.3f * k);
                _puffs[i].localRotation = Quaternion.Euler(40f * i, 90f * k, 0f);
            }
        }
    }
}
