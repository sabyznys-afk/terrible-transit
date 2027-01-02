using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The stereotype of each of the 16 archetypes, by the simulation's archetype id: which of the twelve passenger models it wears, how big it is,
    /// and clothes and signature props made of code-built meshes. PLACEHOLDER art, not owner-approved. Every size is PROVISIONAL, set from the body
    /// widths in ASSET_PIPELINE_RECIPES/passengers_g01 and not yet checked by eye. Presentation only.
    /// Meshes are built once per archetype and shared; all costumes use one material with a small colour strip as its palette.
    /// </summary>
    public sealed partial class PassengerCostume : MonoBehaviour
    {
        public sealed class Look
        {
            public string Id, Model; public float Scale = 1f, Head = 1f, Arms = 1f; public bool Wheelchair;
        }

        static readonly Look[] All =
        {
            new Look { Id = "carl", Model = "carl" },
            new Look { Id = "gertrude", Model = "gertrude" },
            new Look { Id = "zed", Model = "zed" },
            new Look { Id = "brad", Model = "brad", Scale = 1.04f, Head = 0.92f, Arms = 1.2f },
            new Look { Id = "stan", Model = "stan" },
            new Look { Id = "sally", Model = "sally" },
            new Look { Id = "chad", Model = "chad" },
            new Look { Id = "karen", Model = "karen" },
            new Look { Id = "ron_and_rhonda", Model = "ron" },
            new Look { Id = "tina", Model = "tina" },
            new Look { Id = "ian", Model = "ian" },
            new Look { Id = "sid", Model = "sid" },
            new Look { Id = "rita", Model = "karen", Wheelchair = true },
            new Look { Id = "pete", Model = "carl", Scale = 1.03f },
            new Look { Id = "frank", Model = "carl", Scale = 0.94f },
            new Look { Id = "cathy", Model = "karen", Scale = 0.97f, Head = 1.08f },
        };

        public static IReadOnlyList<Look> Looks => All;
        public static Look For(string id) { foreach (var l in All) if (l.Id == id) return l; return null; }

        public string Id { get; private set; }
        /// <summary>Names of the props and clothes this figure wears.</summary>
        public IReadOnlyList<string> Parts => _built.Parts;
        /// <summary>Box round the costume in the figure's own space, before its scale.</summary>
        public Bounds CostumeBounds => _built.Bounds;
        public int Triangles => _built.Triangles;
        public readonly List<MeshRenderer> Renderers = new List<MeshRenderer>();

        Built _built; PassengerFigure _figure; Transform _hips, _chair, _chairSeat, _companion, _legsUp, _legsSat, _legLeft, _legRight; float _standingHips;

        /// <summary>
        /// Dress a freshly spawned figure as this archetype. Call it before the animator first moves the bones: the parts are measured against the
        /// model's rest pose. A second call does nothing. An unknown id leaves the figure as it is and returns null.
        /// </summary>
        public static PassengerCostume Wear(PassengerFigure figure, string id)
        {
            var have = figure.GetComponent<PassengerCostume>(); if (have != null) return have;
            var look = For(id); var animator = figure.Animator;
            if (look == null || animator == null || !animator.isHuman) return null;
            var costume = figure.gameObject.AddComponent<PassengerCostume>();
            costume.Dress(figure, look);
            return costume;
        }

        void Dress(PassengerFigure figure, Look look)
        {
            Id = look.Id; _figure = figure;
            var root = figure.transform; var bones = Bones(figure.Animator);
            _hips = bones["hips"];
            _standingHips = _hips != null ? root.InverseTransformPoint(_hips.position).y : 0.85f;
            _built = Build(look.Id + "/" + figure.Archetype, figure.Archetype, root, bones, m => Recipe(look.Id, m));

            var material = CostumeMaterial(figure.PaletteA);
            foreach (var piece in _built.Pieces)
            {
                Transform parent;
                if (bones.TryGetValue(piece.Bucket, out var bone)) parent = bone != null ? bone : root;
                else parent = Holder(piece.Bucket, root);
                var go = new GameObject("costume_" + look.Id + "_" + piece.Bucket); go.layer = figure.gameObject.layer;
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = piece.Mesh;
                var renderer = go.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
                Renderers.Add(renderer);
                float beside = piece.Mesh.bounds.center.x;
                if (piece.Bucket == "root" && Mathf.Abs(beside) > 0.2f) AtSide(renderer, beside < 0f ? -1 : 1);        // briefcase, cane, racket, flask; not the pram
            }
            // culled together with the body
            CullWithBody(figure, Renderers.ConvertAll(r => (Renderer)r));
            if (look.Head != 1f && bones["head"] != null) bones["head"].localScale *= look.Head;
            if (look.Arms != 1f) foreach (var key in new[] { "lArm", "rArm" }) if (bones[key] != null) bones[key].localScale *= look.Arms;
            root.localScale = Vector3.one * look.Scale;                     // uniform: a stretched skeleton would upset the ragdoll joints
            if (look.Wheelchair) figure.StaySeated();
        }

        static Dictionary<string, Transform> Bones(Animator animator) => new Dictionary<string, Transform>
        {
            { "hips", animator.GetBoneTransform(HumanBodyBones.Hips) }, { "spine", animator.GetBoneTransform(HumanBodyBones.Spine) },
            { "chest", animator.GetBoneTransform(HumanBodyBones.Chest) }, { "head", animator.GetBoneTransform(HumanBodyBones.Head) },
            { "lArm", animator.GetBoneTransform(HumanBodyBones.LeftUpperArm) }, { "rArm", animator.GetBoneTransform(HumanBodyBones.RightUpperArm) },
            { "lHand", animator.GetBoneTransform(HumanBodyBones.LeftHand) }, { "rHand", animator.GetBoneTransform(HumanBodyBones.RightHand) },
        };

        static void CullWithBody(PassengerFigure figure, List<Renderer> renderers)
        {
            var group = figure.GetComponent<LODGroup>();
            if (group == null) return;
            var lods = group.GetLODs();
            for (int i = 0; i < lods.Length; i++)
            {
                var list = new List<Renderer>(lods[i].renderers); list.AddRange(renderers); lods[i].renderers = list.ToArray();
            }
            group.SetLODs(lods);
        }

        Transform Holder(string bucket, Transform root)
        {
            Transform Child(ref Transform field, string name, Transform parent)
            {
                if (field == null) { field = new GameObject(name).transform; field.SetParent(parent, false); }
                return field;
            }
            switch (bucket)
            {
                case "chair": return Child(ref _chair, "Wheelchair", root);
                case "chairSeat": Holder("chair", root); return Child(ref _chairSeat, "Seat", _chair);
                case "comp": return Child(ref _companion, "Companion", root);
                case "compUp": Holder("comp", root); return Child(ref _legsUp, "LegsStanding", _companion);
                case "compUpL": Holder("compUp", root); return Child(ref _legLeft, "LegLeft", _legsUp);
                case "compUpR": Holder("compUp", root); return Child(ref _legRight, "LegRight", _legsUp);
                case "compSat":
                    Holder("comp", root); Child(ref _legsSat, "LegsSitting", _companion); _legsSat.gameObject.SetActive(false); return _legsSat;
                default: return root;
            }
        }

        struct SideThing { public Renderer Renderer; public int Side; }
        readonly List<SideThing> _atSide = new List<SideThing>(); int _wall;
        /// <summary>From this far off the middle of the bus a seat is beside the wall (m).</summary>
        const float WindowSeat = 0.65f;

        void AtSide(Renderer renderer, int side) => _atSide.Add(new SideThing { Renderer = renderer, Side = side });

        /// <summary>Said every frame by the crowd: somebody in a window seat puts away what hangs at their wall side, or it would stick out of the bus.</summary>
        public void InSeat(bool seated)
        {
            float x = transform.localPosition.x;
            int wall = !seated || Mathf.Abs(x) < WindowSeat ? 0 : x < 0f ? -1 : 1;
            if (wall == _wall) return;
            _wall = wall;
            foreach (var t in _atSide) if (t.Renderer != null) t.Renderer.enabled = t.Side != wall;
        }

        /// <summary>The wheelchair and the second half of the pair are not on the skeleton: they follow the hips, upright.</summary>
        void LateUpdate()
        {
            if ((_chair == null && _companion == null) || _hips == null) return;
            if (_figure.Animator == null || !_figure.Animator.isActiveAndEnabled) return;       // the ragdoll has the body: they stay where they were
            var hips = transform.InverseTransformPoint(_hips.position);
            if (_chair != null)
            {
                _chair.localPosition = new Vector3(hips.x, 0f, hips.z);
                if (_chairSeat != null) _chairSeat.localPosition = new Vector3(0f, Mathf.Clamp(hips.y - ChairSeatDrop, 0.32f, 0.66f) - ChairSeat, 0f);
            }
            if (_companion != null)
            {
                // built at the right-hand side; where that is the wall of the bus they go to the aisle side
                _companionSide = Mathf.MoveTowards(_companionSide, _wallOnRight ? -1f : 1f, Time.deltaTime * 4f);
                _companion.localPosition = new Vector3(hips.x + (_companionSide - 1f) * CompanionBeside, hips.y - CompanionHips, hips.z);
                bool sat = hips.y < _standingHips - 0.15f;
                if (_legsUp != null && _legsUp.gameObject.activeSelf == sat) _legsUp.gameObject.SetActive(!sat);
                if (_legsSat != null && _legsSat.gameObject.activeSelf != sat) _legsSat.gameObject.SetActive(sat);
                Step(sat);
            }
        }

        bool _wallOnRight; float _companionSide = 1f;

        /// <summary>Said every frame by the crowd: whether this figure is inside the bus (its parent). The second half of the pair keeps off the wall.</summary>
        public void Aboard(bool inside) => _wallOnRight = inside && transform.localPosition.x * (transform.localRotation * Vector3.right).x > 0.2f;

        /// <summary>Her legs are not skinned: they swing about the hip in time with his walk cycle, so she does not glide.</summary>
        void Step(bool sat)
        {
            if (_legLeft == null || _legRight == null) return;
            bool stepping = !sat && (_figure.Pose == PassengerPose.walk || _figure.Pose == PassengerPose.board_step || _figure.Pose == PassengerPose.exit_step);
            float swing = stepping ? LegSwing * Mathf.Sin(_figure.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime * 2f * Mathf.PI) : 0f;
            var hip = new Vector3(0f, CompanionHips, 0f);
            var forward = Quaternion.Euler(swing, 0f, 0f); var back = Quaternion.Euler(-swing, 0f, 0f);
            _legLeft.localRotation = forward; _legLeft.localPosition = hip - forward * hip;
            _legRight.localRotation = back; _legRight.localPosition = hip - back * hip;
        }

        const float ChairSeat = 0.48f, ChairSeatDrop = 0.11f, CompanionHips = 0.8f, CompanionBeside = 0.66f, LegSwing = 24f;

        // ------------------------------------------------------------ colours, one shared material
        enum Ink { Black, Charcoal, Grey, Silver, White, Cream, Red, Pink, Orange, Yellow, Green, Teal, Blue, Navy, Purple, Lilac, Brown, Tan, Skin, Blonde, Ginger }
        static readonly uint[] Inks = { 0x17171A, 0x34343C, 0x8C8C94, 0xD6D8DE, 0xF5F4EE, 0xF0E2BC, 0xD33030, 0xF26FA8, 0xF07A1E, 0xF7CC1C, 0x3B9E55, 0x14918F,
            0x2F6FD6, 0x1F2A55, 0x6B3FA0, 0xB69BE0, 0x6B4226, 0xC79A5E, 0xE8B48C, 0xF2D675, 0xD9591C };
        static Texture2D _strip;
        static readonly Dictionary<Shader, Material> Materials = new Dictionary<Shader, Material>();

        static Material CostumeMaterial(Material like)
        {
            var shader = like != null ? like.shader : TerribleTransit.Glass.LitMaterial.Shader;
            if (Materials.TryGetValue(shader, out var m) && m != null) return m;
            if (_strip == null)
            {
                _strip = new Texture2D(Inks.Length, 1, TextureFormat.RGBA32, false) { name = "CostumeColours", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int i = 0; i < Inks.Length; i++) _strip.SetPixel(i, 0, new Color32((byte)(Inks[i] >> 16), (byte)(Inks[i] >> 8), (byte)Inks[i], 255));
                _strip.Apply();
            }
            m = like != null ? new Material(like) : new Material(shader);
            m.name = "Costume"; m.hideFlags = HideFlags.HideAndDontSave;
            m.mainTexture = _strip; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", _strip);
            return Materials[shader] = m;
        }

        // ------------------------------------------------------------ meshes, built once per archetype
        sealed class Piece { public string Bucket; public Mesh Mesh; }
        sealed class Built { public readonly List<Piece> Pieces = new List<Piece>(); public readonly List<string> Parts = new List<string>(); public Bounds Bounds; public int Triangles; }
        static readonly Dictionary<string, Built> Cache = new Dictionary<string, Built>();

        static Built Build(string key, string model, Transform root, Dictionary<string, Transform> bones, System.Action<Maker> recipe)
        {
            if (Cache.TryGetValue(key, out var done) && (done.Pieces.Count == 0 || done.Pieces[0].Mesh != null)) return done;
            var maker = new Maker(model, root, bones);
            recipe(maker);
            done = new Built(); bool any = false;
            foreach (var pair in maker.Buckets)
            {
                var verts = pair.Value.Verts;
                foreach (var v in verts) { if (!any) { done.Bounds = new Bounds(v, Vector3.zero); any = true; } else done.Bounds.Encapsulate(v); }
                if (bones.TryGetValue(pair.Key, out var bone) && bone != null)
                    for (int i = 0; i < verts.Count; i++) verts[i] = bone.InverseTransformPoint(root.TransformPoint(verts[i]));
                var tris = new int[verts.Count]; for (int i = 0; i < tris.Length; i++) tris[i] = i;       // flat shaded: no shared corners
                var mesh = new Mesh { name = "costume_" + key + "_" + pair.Key, hideFlags = HideFlags.HideAndDontSave };
                mesh.SetVertices(verts); mesh.SetUVs(0, pair.Value.Uvs); mesh.triangles = tris; mesh.RecalculateNormals(); mesh.RecalculateBounds();
                done.Pieces.Add(new Piece { Bucket = pair.Key, Mesh = mesh }); done.Triangles += tris.Length / 3;
            }
            done.Parts.AddRange(maker.Parts);
            return Cache[key] = done;
        }

        sealed class Bucket { public readonly List<Vector3> Verts = new List<Vector3>(); public readonly List<Vector2> Uvs = new List<Vector2>(); }

        /// <summary>Shapes in the figure's own space (metres, +z forward, feet at 0), each filed under the bone it moves with.</summary>
        sealed class Maker
        {
            public readonly Dictionary<string, Bucket> Buckets = new Dictionary<string, Bucket>();
            public readonly List<string> Parts = new List<string>();
            readonly Transform _root; readonly Dictionary<string, Transform> _bones;
            public readonly float H;                                // height of the model (Art/WN/Passengers/manifest.json)
            public readonly float Width, Front, Back;               // half width and depths of the model's trunk at its widest
            string _bucket = "root";

            public Maker(string model, Transform root, Dictionary<string, Transform> bones)
            {
                _root = root; _bones = bones;
                switch (model)
                {
                    case "gertrude": H = 1.55f; Width = 0.20f; Front = 0.15f; Back = 0.16f; break;
                    case "zed": H = 1.93f; Width = 0.19f; Front = 0.11f; Back = 0.11f; break;
                    case "brad": H = 1.83f; Width = 0.29f; Front = 0.17f; Back = 0.14f; break;
                    case "stan": H = 1.68f; Width = 0.23f; Front = 0.18f; Back = 0.14f; break;
                    case "sally": H = 1.68f; Width = 0.19f; Front = 0.13f; Back = 0.11f; break;
                    case "chad": H = 1.90f; Width = 0.27f; Front = 0.15f; Back = 0.13f; break;
                    case "karen": H = 1.70f; Width = 0.19f; Front = 0.15f; Back = 0.11f; break;
                    case "ron": H = 1.74f; Width = 0.30f; Front = 0.21f; Back = 0.16f; break;
                    case "tina": H = 1.54f; Width = 0.17f; Front = 0.10f; Back = 0.10f; break;
                    case "ian": H = 1.40f; Width = 0.14f; Front = 0.08f; Back = 0.09f; break;
                    case "sid": H = 1.86f; Width = 0.23f; Front = 0.14f; Back = 0.12f; break;
                    default: H = 1.76f; Width = 0.22f; Front = 0.14f; Back = 0.13f; break;
                }
            }

            public Vector3 At(string bone) => _bones.TryGetValue(bone, out var t) && t != null ? _root.InverseTransformPoint(t.position) : new Vector3(0f, H * 0.5f, 0f);
            public Vector3 HeadCentre => new Vector3(At("head").x, H - 0.175f * H / 1.75f, At("head").z + 0.01f);
            public float HeadR => 0.165f * H / 1.75f;
            public float Y(float share) => H * share;

            public Maker On(string bucket, string part = null)
            {
                _bucket = bucket; if (part != null && !Parts.Contains(part)) Parts.Add(part); return this;
            }

            void Add(List<Vector3> tris, Ink ink)
            {
                if (!Buckets.TryGetValue(_bucket, out var b)) Buckets[_bucket] = b = new Bucket();
                // every shape is closed, so the sign of its volume says whether it is wound outwards
                float volume = 0f; var o = tris[0];
                for (int i = 0; i < tris.Count; i += 3) volume += Vector3.Dot(tris[i] - o, Vector3.Cross(tris[i + 1] - o, tris[i + 2] - o));
                var uv = new Vector2(((int)ink + 0.5f) / Inks.Length, 0.5f);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    b.Verts.Add(tris[i]); b.Verts.Add(tris[i + (volume < 0f ? 2 : 1)]); b.Verts.Add(tris[i + (volume < 0f ? 1 : 2)]);
                    b.Uvs.Add(uv); b.Uvs.Add(uv); b.Uvs.Add(uv);
                }
            }

            /// <summary>A closed skin over rings of equal length, capped at both ends.</summary>
            void Loft(List<Vector3[]> rings, Ink ink)
            {
                var t = new List<Vector3>(); int n = rings[0].Length;
                for (int r = 0; r + 1 < rings.Count; r++)
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 a = rings[r][i], b = rings[r][(i + 1) % n], c = rings[r + 1][(i + 1) % n], d = rings[r + 1][i];
                        t.Add(a); t.Add(d); t.Add(c); t.Add(a); t.Add(c); t.Add(b);
                    }
                for (int end = 0; end < 2; end++)
                {
                    var ring = rings[end == 0 ? 0 : rings.Count - 1]; var mid = Vector3.zero; foreach (var p in ring) mid += p; mid /= n;
                    for (int i = 0; i < n; i++)
                    {
                        t.Add(mid); t.Add(ring[end == 0 ? i : (i + 1) % n]); t.Add(ring[end == 0 ? (i + 1) % n : i]);
                    }
                }
                Add(t, ink);
            }

            public void Box(Vector3 centre, Vector3 size, Ink ink, Quaternion? turn = null)
            {
                var q = turn ?? Quaternion.identity; var h = size * 0.5f;
                Vector3[] Face(float y) => new[] { centre + q * new Vector3(-h.x, y, -h.z), centre + q * new Vector3(h.x, y, -h.z), centre + q * new Vector3(h.x, y, h.z), centre + q * new Vector3(-h.x, y, h.z) };
                Loft(new List<Vector3[]> { Face(-h.y), Face(h.y) }, ink);
            }

            /// <summary>A round bar from one point to another, its radius going from r0 to r1.</summary>
            public void Rod(Vector3 from, Vector3 to, float r0, float r1, Ink ink, int sides = 8)
            {
                var q = Quaternion.FromToRotation(Vector3.up, to - from);
                Vector3[] Ring(Vector3 c, float r) { var p = new Vector3[sides]; for (int i = 0; i < sides; i++) { float a = i * Mathf.PI * 2f / sides; p[i] = c + q * new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); } return p; }
                Loft(new List<Vector3[]> { Ring(from, r0), Ring(to, r1) }, ink);
            }

            public void Ball(Vector3 centre, Vector3 radii, Ink ink, int sides = 8)
            {
                var rings = new List<Vector3[]>();
                for (int k = 0; k <= 4; k++)
                {
                    float lat = Mathf.Lerp(-80f, 80f, k / 4f) * Mathf.Deg2Rad; var p = new Vector3[sides];
                    for (int i = 0; i < sides; i++) { float a = i * Mathf.PI * 2f / sides; p[i] = centre + Vector3.Scale(radii, new Vector3(Mathf.Cos(a) * Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Sin(a) * Mathf.Cos(lat))); }
                    rings.Add(p);
                }
                Loft(rings, ink);
            }

            /// <summary>A hoop round the axis turn*up.</summary>
            public void Hoop(Vector3 centre, float radius, float thick, Quaternion turn, Ink ink, int around = 12)
            {
                const int n = 4; var t = new List<Vector3>();
                Vector3 P(int i, int k)
                {
                    float a = i * Mathf.PI * 2f / around, b = k * Mathf.PI * 2f / n; var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    return centre + turn * (dir * (radius + thick * Mathf.Cos(b)) + Vector3.up * (thick * Mathf.Sin(b)));
                }
                for (int i = 0; i < around; i++)
                    for (int k = 0; k < n; k++) { var a = P(i, k); var b = P(i + 1, k); var c = P(i + 1, k + 1); var d = P(i, k + 1); t.Add(a); t.Add(d); t.Add(c); t.Add(a); t.Add(c); t.Add(b); }
                Add(t, ink);
            }

            /// <summary>Cloth round the trunk: one ring per (height, half width, front depth, back depth).</summary>
            public void Shell(Ink ink, params Vector4[] levels)
            {
                const int n = 12; var rings = new List<Vector3[]>();
                foreach (var l in levels)
                {
                    var p = new Vector3[n];
                    for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n, s = Mathf.Sin(a); p[i] = new Vector3(Mathf.Cos(a) * l.y, l.x, s * (s > 0f ? l.z : l.w)); }
                    rings.Add(p);
                }
                Loft(rings, ink);
            }

            public void Top(Ink ink, float low = 0.53f, float ease = 0.012f) => Shell(ink,
                new Vector4(Y(low), Width * 0.82f + ease, Front + ease, Back + ease), new Vector4(Y(0.66f), Width + ease, Front + ease, Back + ease),
                new Vector4(Y(0.735f), Width * 0.95f + ease, Front * 0.8f + ease, Back + ease), new Vector4(Y(0.765f), Width * 0.4f, Front * 0.5f, Back * 0.6f));

            public void Skirt(Ink ink, float hem) => Shell(ink,
                new Vector4(Y(hem), Width + 0.05f, Front + 0.05f, Back + 0.05f), new Vector4(Y(0.55f), Width * 0.82f + 0.02f, Front + 0.02f, Back + 0.02f));

            public void Scarf(Ink ink) { Hoop(new Vector3(0f, Y(0.765f), 0f), 0.105f * H / 1.75f, 0.035f, Quaternion.identity, ink); Box(new Vector3(0.05f, Y(0.695f), Front - 0.032f), new Vector3(0.07f, Y(0.137f), 0.035f), ink, Quaternion.Euler(-29f, 0f, 0f)); }          // the tail leans back to follow the chest

            /// <summary>A hat: a crown on the top of the head, with a brim when it has one.</summary>
            public void Hat(Ink crown, float crownRadius, float height, float brim, Ink band)
            {
                var c = HeadCentre; float y = c.y + HeadR * 0.62f;
                Rod(new Vector3(c.x, y, c.z), new Vector3(c.x, y + height, c.z), crownRadius, crownRadius * 0.82f, crown, 10);
                Rod(new Vector3(c.x, y + 0.005f, c.z), new Vector3(c.x, y + 0.04f, c.z), crownRadius + 0.006f, crownRadius + 0.004f, band, 10);
                if (brim > 0f) Rod(new Vector3(c.x, y - 0.012f, c.z), new Vector3(c.x, y + 0.01f, c.z), brim, brim, crown, 12);
            }

            public void Specs(Ink ink, float size, float lift)
            {
                var c = HeadCentre; float z = c.z + HeadR * 1.04f, y = c.y + lift;
                for (int k = -1; k <= 1; k += 2) Hoop(new Vector3(c.x + k * size * 1.25f, y, z), size, size * 0.24f, Quaternion.Euler(90f, 0f, 0f), ink, 8);
                Box(new Vector3(c.x, y, z), new Vector3(size * 0.6f, size * 0.22f, 0.012f), ink);
            }

            /// <summary>Where something held in this hand is, <paramref name="hang"/> metres below the fist once the arm hangs (the rest pose has the arms out).</summary>
            public Vector3 Held(string hand, float hang) { var p = At(hand); return p + new Vector3(Mathf.Sign(p.x) * hang, 0f, 0f); }
        }

        static void Recipe(string id, Maker m)
        {
            var head = m.HeadCentre; float r = m.HeadR, w = m.Width;
            switch (id)
            {
                case "carl":            // the commuter
                    m.On("root", "briefcase").Box(new Vector3(-(w + 0.19f), 0.56f, 0.02f), new Vector3(0.11f, 0.29f, 0.42f), Ink.Brown);
                    m.Box(new Vector3(-(w + 0.19f), 0.73f, 0.02f), new Vector3(0.04f, 0.05f, 0.14f), Ink.Black);
                    m.On("chest", "folded_newspaper").Box(new Vector3(w + 0.03f, m.Y(0.63f), 0.04f), new Vector3(0.05f, 0.09f, 0.36f), Ink.White);
                    m.On("head", "earbuds"); for (int k = -1; k <= 1; k += 2) m.Ball(head + new Vector3(k * r * 1.04f, -0.02f, 0f), Vector3.one * 0.028f, Ink.White, 6);
                    break;
                case "gertrude":        // the old lady
                    m.On("head", "grey_bun").Ball(head + new Vector3(0f, r * 0.95f, -r * 0.55f), new Vector3(0.085f, 0.075f, 0.085f), Ink.Silver);
                    m.On("chest", "shawl").Shell(Ink.Purple, new Vector4(m.Y(0.64f), w + 0.05f, 0.17f, 0.20f), new Vector4(m.Y(0.75f), 0.10f, 0.10f, 0.14f));
                    m.On("root", "walking_cane").Rod(new Vector3(w + 0.20f, 0f, 0.14f), new Vector3(w + 0.14f, 0.78f, 0.10f), 0.018f, 0.018f, Ink.Brown, 6);
                    m.Hoop(new Vector3(w + 0.14f, 0.80f, 0.10f), 0.045f, 0.018f, Quaternion.Euler(0f, 0f, 90f), Ink.Brown, 8);
                    break;
                case "zed":             // the loner in a hoodie
                    m.On("head", "hood").Ball(head + new Vector3(0f, 0.02f, -r * 0.42f), new Vector3(r * 1.28f, r * 1.3f, r * 1.05f), Ink.Charcoal, 10);
                    m.On("chest", "backpack").Box(new Vector3(0f, m.Y(0.64f), -(m.Back + 0.11f)), new Vector3(0.30f, 0.40f, 0.18f), Ink.Purple);
                    m.Box(new Vector3(0f, m.Y(0.60f), -(m.Back + 0.215f)), new Vector3(0.22f, 0.15f, 0.04f), Ink.Charcoal);
                    break;
                case "brad":            // the gym bro
                    m.On("chest", "tank_top").Top(Ink.Red, 0.55f);
                    foreach (var side in new[] { "lArm", "rArm" })
                    {
                        var s = m.At(side); float out_ = Mathf.Sign(s.x);
                        m.On(side, "biceps").Ball(s + new Vector3(out_ * 0.12f, 0.01f, 0f), new Vector3(0.12f, 0.095f, 0.095f), Ink.Skin);
                        m.Ball(s + new Vector3(out_ * 0.01f, 0.01f, 0f), new Vector3(0.09f, 0.085f, 0.09f), Ink.Skin);
                    }
                    m.On("head", "sweatband").Hoop(head + new Vector3(0f, r * 0.42f, 0f), r * 1.02f, 0.024f, Quaternion.identity, Ink.Yellow);
                    var fist = m.Held("rHand", 0.07f);
                    m.On("rHand", "dumbbell").Rod(fist + new Vector3(0f, 0f, -0.15f), fist + new Vector3(0f, 0f, 0.15f), 0.02f, 0.02f, Ink.Silver, 6);
                    for (int k = -1; k <= 1; k += 2) m.Rod(fist + new Vector3(0f, 0f, k * 0.11f), fist + new Vector3(0f, 0f, k * 0.19f), 0.09f, 0.09f, Ink.Black);
                    break;
                case "stan":            // the stickler
                    m.On("head", "bowler_hat").Hat(Ink.Black, r * 0.86f, 0.14f, r * 1.3f, Ink.Grey);
                    m.On("chest", "bow_tie"); for (int k = -1; k <= 1; k += 2) m.Ball(new Vector3(k * 0.045f, m.Y(0.74f), m.Front - 0.01f), new Vector3(0.045f, 0.028f, 0.022f), Ink.Red, 6);
                    var clip = m.Held("lHand", 0.08f);
                    m.On("lHand", "clipboard").Box(clip, new Vector3(0.30f, 0.025f, 0.22f), Ink.Tan);
                    m.Box(clip + new Vector3(0f, 0.016f, 0f), new Vector3(0.25f, 0.008f, 0.18f), Ink.White);
                    break;
                case "sally":           // the exhausted night shifter
                    m.On("head", "sleep_mask").Box(head + new Vector3(0f, r * 0.55f, r * 0.94f), new Vector3(r * 1.5f, 0.07f, 0.035f), Ink.Navy);
                    m.Hoop(head + new Vector3(0f, r * 0.55f, 0f), r * 1.02f, 0.01f, Quaternion.identity, Ink.Navy);
                    m.On("chest", "blanket_wrap").Shell(Ink.Lilac, new Vector4(m.Y(0.63f), w + 0.06f, m.Front + 0.04f, m.Back + 0.09f), new Vector4(m.Y(0.755f), 0.11f, 0.10f, 0.10f));
                    break;
                case "chad":            // the entitled preppy
                    m.On("chest", "popped_collar").Hoop(new Vector3(0f, m.Y(0.772f), 0f), 0.115f, 0.035f, Quaternion.Euler(-12f, 0f, 0f), Ink.Pink);
                    m.On("chest", "sweater_on_shoulders").Shell(Ink.Yellow, new Vector4(m.Y(0.70f), w + 0.03f, 0.05f, m.Back + 0.06f), new Vector4(m.Y(0.75f), w * 0.8f, 0.05f, m.Back + 0.03f));
                    for (int k = -1; k <= 1; k += 2) m.Rod(new Vector3(k * w * 0.7f, m.Y(0.74f), 0.06f), new Vector3(0f, m.Y(0.66f), m.Front + 0.03f), 0.04f, 0.028f, Ink.Yellow, 6);
                    m.On("root", "tennis_racket").Rod(new Vector3(-(w + 0.22f), 0.45f, -0.08f), new Vector3(-(w + 0.22f), 0.82f, -0.08f), 0.02f, 0.02f, Ink.Black, 6);
                    m.Hoop(new Vector3(-(w + 0.22f), 1.02f, -0.08f), 0.17f, 0.022f, Quaternion.Euler(90f, 0f, 0f), Ink.White);
                    break;
                case "karen":           // wants the manager
                    m.On("head", "big_bob").Ball(head + new Vector3(0f, r * 0.45f, -r * 0.3f), new Vector3(r * 1.35f, r * 1.05f, r * 1.15f), Ink.Blonde, 10);
                    m.Ball(head + new Vector3(r * 0.95f, -r * 0.25f, 0f), new Vector3(r * 0.45f, r * 0.95f, r * 0.7f), Ink.Blonde);
                    m.Ball(head + new Vector3(-r * 0.95f, r * 0.05f, -r * 0.2f), new Vector3(r * 0.4f, r * 0.65f, r * 0.6f), Ink.Blonde);
                    m.On("head", "sunglasses_up"); for (int k = -1; k <= 1; k += 2) m.Box(head + new Vector3(k * 0.065f, r * 1.12f, r * 0.75f), new Vector3(0.105f, 0.03f, 0.07f), Ink.Black);
                    var bag = m.Held("lHand", 0.17f);
                    m.On("lHand", "huge_handbag").Box(bag, new Vector3(0.24f, 0.15f, 0.36f), Ink.Red);
                    m.Hoop(m.Held("lHand", 0.04f), 0.08f, 0.012f, Quaternion.identity, Ink.Black, 8);
                    break;
                case "ron_and_rhonda":  // the inseparable pair in matching knitwear: Ron's jumper and bobble hat are in his model
                    m.On("chest", "matching_scarf").Scarf(Ink.Red);
                    Rhonda(m, CompanionBeside);          // clear of his arms, which hang out round the belly
                    break;
                case "tina":            // the tourist: sun hat and rucksack are in her model
                    m.On("chest", "camera").Box(new Vector3(0f, m.Y(0.64f), m.Front + 0.05f), new Vector3(0.16f, 0.11f, 0.07f), Ink.Black);
                    m.Rod(new Vector3(0f, m.Y(0.64f), m.Front + 0.07f), new Vector3(0f, m.Y(0.64f), m.Front + 0.14f), 0.035f, 0.04f, Ink.Silver);
                    for (int k = -1; k <= 1; k += 2) m.Rod(new Vector3(k * 0.07f, m.Y(0.66f), m.Front + 0.03f), new Vector3(k * 0.08f, m.Y(0.75f), m.Front * 0.5f), 0.008f, 0.008f, Ink.Black, 4);
                    var map = m.Held("rHand", 0.10f);
                    m.On("rHand", "open_map").Box(map, new Vector3(0.26f, 0.012f, 0.36f), Ink.Cream);
                    m.Box(map + new Vector3(0f, 0.009f, 0f), new Vector3(0.05f, 0.006f, 0.32f), Ink.Blue);
                    break;
                case "ian":             // the small bookish one
                    m.On("head", "round_glasses").Specs(Ink.Black, 0.052f, -0.01f);
                    m.On("chest", "hugged_book").Box(new Vector3(0.01f, m.Y(0.635f), m.Front + 0.06f), new Vector3(0.24f, 0.30f, 0.06f), Ink.Orange);
                    m.Box(new Vector3(0.015f, m.Y(0.635f), m.Front + 0.058f), new Vector3(0.245f, 0.27f, 0.04f), Ink.White);
                    break;
                case "sid":             // the shady one: long coat, turned-up collar and trilby are in his model
                    m.On("head", "dark_glasses").Box(head + new Vector3(0f, 0.005f, r * 1.05f), new Vector3(r * 1.6f, 0.05f, 0.02f), Ink.Black);
                    var parcel = m.Held("lHand", 0.13f);
                    m.On("lHand", "brown_parcel").Box(parcel, new Vector3(0.16f, 0.12f, 0.26f), Ink.Tan);
                    m.Box(parcel, new Vector3(0.17f, 0.13f, 0.02f), Ink.Brown);
                    break;
                case "rita":            // in her wheelchair
                    Wheelchair(m);
                    m.On("hips", "lap_blanket").Box(m.At("hips") + new Vector3(0f, -0.02f, 0.20f), new Vector3(0.40f, 0.20f, 0.36f), Ink.Teal);
                    m.On("head", "knitted_beret").Ball(head + new Vector3(0.03f, r * 0.9f, -0.01f), new Vector3(r * 1.15f, r * 0.42f, r * 1.15f), Ink.Purple, 10);
                    break;
                case "pete":            // the parent with the pram
                    Pram(m, m.Front + 0.50f);
                    m.On("chest", "changing_bag").Box(new Vector3(-(w + 0.08f), m.Y(0.55f), -0.04f), new Vector3(0.14f, 0.26f, 0.30f), Ink.Green);
                    m.Rod(new Vector3(-(w + 0.08f), m.Y(0.61f), -0.04f), new Vector3(-w * 0.6f, m.Y(0.765f), 0f), 0.018f, 0.018f, Ink.Black, 4);
                    var bottle = m.Held("rHand", 0.06f);
                    m.On("rHand", "baby_bottle").Rod(bottle + new Vector3(0f, -0.02f, -0.05f), bottle + new Vector3(0f, -0.02f, 0.10f), 0.045f, 0.045f, Ink.White);
                    m.Rod(bottle + new Vector3(0f, -0.02f, 0.10f), bottle + new Vector3(0f, -0.02f, 0.15f), 0.03f, 0.008f, Ink.Orange);
                    break;
                case "frank":           // the retired driver
                    m.On("chest", "navy_cardigan").Top(Ink.Navy);
                    m.On("chest", "company_badge").Ball(new Vector3(0.11f, m.Y(0.69f), m.Front + 0.02f), new Vector3(0.042f, 0.042f, 0.014f), Ink.Yellow);
                    m.On("spine", "paunch").Ball(new Vector3(0f, m.Y(0.57f), 0.07f), new Vector3(w + 0.02f, 0.15f, m.Front + 0.04f), Ink.Navy, 10);
                    m.On("head", "flat_cap").Ball(head + new Vector3(0f, r * 0.82f, 0.01f), new Vector3(r * 1.18f, r * 0.40f, r * 1.22f), Ink.Grey, 10);
                    m.Box(head + new Vector3(0f, r * 0.70f, r * 1.15f), new Vector3(r * 1.2f, 0.028f, 0.09f), Ink.Grey);
                    m.On("head", "big_moustache"); for (int k = -1; k <= 1; k += 2) m.Ball(head + new Vector3(k * 0.045f, -r * 0.42f, r * 0.98f), new Vector3(0.058f, 0.024f, 0.026f), Ink.Silver, 6);
                    m.On("root", "thermos").Rod(new Vector3(w + 0.17f, 0.62f, 0.02f), new Vector3(w + 0.17f, 0.92f, 0.02f), 0.058f, 0.058f, Ink.Green);
                    m.Rod(new Vector3(w + 0.17f, 0.92f, 0.02f), new Vector3(w + 0.17f, 0.98f, 0.02f), 0.045f, 0.045f, Ink.Silver);
                    break;
                case "cathy":           // the chatterbox
                    m.On("chest", "yellow_coat").Top(Ink.Yellow, 0.53f, 0.022f);
                    m.On("hips", "yellow_coat").Skirt(Ink.Yellow, 0.36f);
                    m.On("head", "curly_mane");
                    for (int i = 0; i < 14; i++)
                    {
                        float a = Mathf.Lerp(50f, 310f, (i % 7) / 6f) * Mathf.Deg2Rad, up = i < 7 ? 0.75f : -0.05f;
                        m.Ball(head + new Vector3(Mathf.Sin(a) * r * 1.12f, r * up, Mathf.Cos(a) * r * 1.02f), Vector3.one * (r * 0.52f), Ink.Ginger, 6);
                    }
                    m.Ball(head + new Vector3(0f, r * 1.05f, -r * 0.1f), new Vector3(r, r * 0.55f, r), Ink.Ginger);
                    m.On("head", "hoop_earrings"); for (int k = -1; k <= 1; k += 2) m.Hoop(head + new Vector3(k * r * 1.3f, -r * 0.75f, 0.03f), 0.045f, 0.01f, Quaternion.Euler(90f, 0f, 0f), Ink.Teal, 8);
                    m.On("rHand", "pink_phone").Box(m.Held("rHand", 0.08f), new Vector3(0.18f, 0.028f, 0.095f), Ink.Pink);
                    break;
            }
        }

        /// <summary>The second half of the pair, a shorter woman at the first one's side in the same knitwear.</summary>
        static void Rhonda(Maker m, float x)
        {
            var side = new Vector3(x, 0f, 0f); float h = CompanionHips;
            m.On("comp", "rhonda").Shell(Ink.Green, At(h - 0.04f, 0.17f, 0.11f), At(h + 0.25f, 0.16f, 0.12f), At(h + 0.46f, 0.07f, 0.06f));
            Offset(m, "comp", side);
            var head = side + new Vector3(0f, h + 0.62f, 0f);
            m.On("comp").Ball(head, new Vector3(0.14f, 0.155f, 0.14f), Ink.Skin, 10);
            m.Ball(head + new Vector3(0f, 0.01f, -0.06f), new Vector3(0.165f, 0.17f, 0.12f), Ink.Brown, 10);
            for (int k = -1; k <= 1; k += 2) m.Ball(head + new Vector3(k * 0.05f, 0f, 0.135f), Vector3.one * 0.018f, Ink.Black, 6);
            m.Rod(head + new Vector3(0f, 0.09f, 0f), head + new Vector3(0f, 0.20f, 0f), 0.13f, 0.11f, Ink.Red, 10);
            m.Ball(head + new Vector3(0f, 0.24f, 0f), Vector3.one * 0.06f, Ink.White);
            m.Hoop(side + new Vector3(0f, h + 0.47f, 0f), 0.08f, 0.033f, Quaternion.identity, Ink.Red);
            for (int k = -1; k <= 1; k += 2)
            {
                m.Rod(side + new Vector3(k * 0.19f, h + 0.40f, 0f), side + new Vector3(k * 0.21f, h + 0.02f, 0.02f), 0.05f, 0.038f, Ink.Green, 6);
                float legX = x + k * 0.075f;
                m.On(k < 0 ? "compUpL" : "compUpR").Rod(new Vector3(legX, h, 0f), new Vector3(legX, 0.02f, 0f), 0.072f, 0.05f, Ink.Blue);
                m.On("compSat").Rod(new Vector3(legX, h, 0f), new Vector3(legX, h, 0.36f), 0.072f, 0.06f, Ink.Blue);
                m.Rod(new Vector3(legX, h, 0.36f), new Vector3(legX, h - 0.54f, 0.38f), 0.058f, 0.048f, Ink.Blue);
                m.On("comp");
            }
        }

        static Vector4 At(float y, float width, float depth) => new Vector4(y, width, depth, depth);
        static void Offset(Maker m, string bucket, Vector3 by) { var v = m.Buckets[bucket].Verts; for (int i = 0; i < v.Count; i++) v[i] += by; }

        static void Wheelchair(Maker m)
        {
            var axle = Quaternion.Euler(0f, 0f, 90f);
            m.On("chair", "wheelchair");
            for (int k = -1; k <= 1; k += 2)
            {
                m.Hoop(new Vector3(k * 0.31f, 0.30f, -0.05f), 0.27f, 0.028f, axle, Ink.Black, 16);
                m.Hoop(new Vector3(k * 0.35f, 0.30f, -0.05f), 0.22f, 0.012f, axle, Ink.Silver, 16);
                m.Box(new Vector3(k * 0.31f, 0.30f, -0.05f), new Vector3(0.02f, 0.50f, 0.025f), Ink.Silver);
                m.Box(new Vector3(k * 0.31f, 0.30f, -0.05f), new Vector3(0.02f, 0.025f, 0.50f), Ink.Silver);
                m.Hoop(new Vector3(k * 0.22f, 0.08f, 0.38f), 0.06f, 0.022f, axle, Ink.Black, 10);
                m.Rod(new Vector3(k * 0.24f, 0.48f, 0.22f), new Vector3(k * 0.22f, 0.10f, 0.38f), 0.016f, 0.016f, Ink.Silver, 6);
            }
            m.Box(new Vector3(0f, 0.09f, 0.46f), new Vector3(0.36f, 0.025f, 0.14f), Ink.Grey);
            m.On("chairSeat").Box(new Vector3(0f, ChairSeat, 0f), new Vector3(0.50f, 0.05f, 0.42f), Ink.Navy);
            m.Box(new Vector3(0f, ChairSeat + 0.27f, -0.23f), new Vector3(0.46f, 0.46f, 0.05f), Ink.Navy);
            for (int k = -1; k <= 1; k += 2)
            {
                m.Box(new Vector3(k * 0.27f, ChairSeat + 0.19f, -0.02f), new Vector3(0.05f, 0.035f, 0.34f), Ink.Black);
                m.Rod(new Vector3(k * 0.20f, ChairSeat + 0.48f, -0.24f), new Vector3(k * 0.20f, ChairSeat + 0.48f, -0.37f), 0.022f, 0.022f, Ink.Black, 6);
            }
        }

        static void Pram(Maker m, float z)
        {
            var axle = Quaternion.Euler(0f, 0f, 90f);
            m.On("root", "pram");
            m.Box(new Vector3(0f, 0.55f, z + 0.08f), new Vector3(0.42f, 0.22f, 0.62f), Ink.Blue);
            m.Ball(new Vector3(0f, 0.68f, z + 0.29f), new Vector3(0.23f, 0.24f, 0.21f), Ink.Navy, 10);
            m.Ball(new Vector3(0f, 0.68f, z + 0.02f), Vector3.one * 0.09f, Ink.Skin, 10);
            m.Box(new Vector3(0f, 0.65f, z - 0.08f), new Vector3(0.36f, 0.06f, 0.20f), Ink.Cream);
            for (int k = -1; k <= 1; k += 2)
            {
                for (int e = -1; e <= 1; e += 2) m.Hoop(new Vector3(k * 0.23f, 0.12f, z + 0.08f + e * 0.25f), 0.095f, 0.028f, axle, Ink.Black);
                m.Rod(new Vector3(k * 0.19f, 0.12f, z - 0.17f), new Vector3(k * 0.19f, 0.46f, z + 0.20f), 0.015f, 0.015f, Ink.Silver, 6);
                m.Rod(new Vector3(k * 0.19f, 0.55f, z - 0.20f), new Vector3(k * 0.19f, 0.95f, z - 0.38f), 0.018f, 0.018f, Ink.Silver, 6);
            }
            m.Rod(new Vector3(-0.21f, 0.95f, z - 0.38f), new Vector3(0.21f, 0.95f, z - 0.38f), 0.025f, 0.025f, Ink.Black);
        }
    }
}
