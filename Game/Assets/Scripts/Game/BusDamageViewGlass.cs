using System;
using System.Collections.Generic;
using TerribleTransit.Glass;
using TerribleTransit.Sim;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The bus's own windows, one pane at a time, and the parts a hard hit tears off. A cracked pane gets fine lines; a shattered
    /// one is really open: the model's glass is switched off (side windows share one mesh a side, so the whole ones are drawn again
    /// with the same glass) and jagged edges stay in the frame until the pane is mended. Picture only: no gameplay reads it.
    /// </summary>
    public sealed partial class BusDamageView
    {
        readonly List<Renderer> _screenGlass = new List<Renderer>(), _rearGlass = new List<Renderer>();
        readonly List<Renderer>[] _sideGlass = { new List<Renderer>(), new List<Renderer>() };
        readonly List<(Renderer drawn, int slot, Material glass)>[] _doorGlass = { new List<(Renderer, int, Material)>(), new List<(Renderer, int, Material)>() };
        readonly PaneStage[] _stage = new PaneStage[BusGlazing.PaneCount];
        readonly List<GameObject>[] _paneBuilt = new List<GameObject>[BusGlazing.PaneCount];
        readonly List<GameObject>[] _wholeSide = { new List<GameObject>(), new List<GameObject>() };
        readonly int[] _openSide = new int[2];
        Material _gone;

        static readonly BusZone[] Detachable = { BusZone.FrontBumper, BusZone.RearBumper, BusZone.MirrorLeft, BusZone.MirrorRight };
        static readonly string[] DetachableParts = { "bumper_front", "bumper_rear", "mirror_left", "mirror_right" };
        readonly bool[] _off = new bool[4];
        readonly List<Renderer>[] _hidden = { new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };

        /// <summary>The stage a pane is drawn at.</summary>
        public PaneStage DrawnPane(int pane) => _stage[pane];
        /// <summary>Is this bumper or mirror torn off and not drawn on the bus?</summary>
        public bool DrawnDetached(BusZone zone) { int i = Array.IndexOf(Detachable, zone); return i >= 0 && _off[i]; }

        // the model's glass, found once, before anything is hung on it
        void RememberGlass(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string name = BaseName(r.name);
                if (name == "glass_windscreen") _screenGlass.Add(r);
                else if (name == "glass_rear") _rearGlass.Add(r);
                else if (name == "glass_side_left") _sideGlass[0].Add(r);
                else if (name == "glass_side_right") _sideGlass[1].Add(r);
                else if (name.StartsWith("door_", StringComparison.Ordinal) && name.Contains("_leaf_"))
                {
                    int door = name.StartsWith("door_front", StringComparison.Ordinal) ? 0 : 1;
                    var materials = r.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                        if (materials[i] != null && materials[i].name.StartsWith("tt_glass", StringComparison.Ordinal)) _doorGlass[door].Add((r, i, materials[i]));
                }
            }
        }

        // ------------------------------------------------------------ where the panes are

        Wall PaneWall(int pane) =>
            pane == BusGlazing.Windscreen ? Front(_l - 0.050f) : pane == BusGlazing.RearWindow ? Rear(-_l + 0.040f)
            : pane == BusGlazing.DoorFront || pane == BusGlazing.DoorMiddle ? Flank(1f, _w - 0.055f)
            : Flank(pane < BusGlazing.FirstRight ? -1f : 1f, _w - 0.060f);

        Rect PaneRect(BusGlazing glazing, int pane)
        {
            if (pane == BusGlazing.Windscreen)
            {
                float half = Mathf.Min(0.90f, _w - 0.37f);                       // the pane bends at its ends, the flat part is this
                return Rect.MinMaxRect(-half, 1.13f + _lift, half, 2.41f + _lift);
            }
            if (pane == BusGlazing.RearWindow) return Rect.MinMaxRect(-glazing.RearHalf, BusGlazing.RearLow + _lift, glazing.RearHalf, BusGlazing.RearHigh + _lift);
            if (pane == BusGlazing.DoorFront || pane == BusGlazing.DoorMiddle)
            {
                float z = pane == BusGlazing.DoorFront ? _doorFront : _doorMiddle;
                return Rect.MinMaxRect(z - _doorHalf + 0.07f, 1.18f + _lift, z + _doorHalf - 0.07f, 2.22f + _lift);
            }
            var span = glazing.SideSpan(pane);
            return Rect.MinMaxRect(span.Z0 - 0.02f, glazing.WindowLow - 0.02f + _lift, span.Z1 + 0.02f, glazing.WindowHigh + 0.02f + _lift);
        }

        /// <summary>A pane in the bus's own frame: its middle, the way out of the bus, its width and height.</summary>
        public bool PaneFrame(BusGlazing glazing, int pane, out Vector3 centre, out Vector3 outward, out Vector2 size)
        {
            centre = outward = default; size = default;
            if (glazing == null || !glazing.Exists(pane)) return false;
            var wall = PaneWall(pane); var rect = PaneRect(glazing, pane);
            centre = wall.At(rect.center.x, rect.center.y); outward = wall.Out; size = rect.size;
            return true;
        }

        // ------------------------------------------------------------ drawing

        bool GlassChanged(BusBodyDamage body)
        {
            for (int i = 0; i < BusGlazing.PaneCount; i++) if (body.Pane(i) != _stage[i]) return true;
            for (int i = 0; i < Detachable.Length; i++) if (body.Detached(Detachable[i]) != _off[i]) return true;
            return false;
        }

        // only what changed is built again; the doors must be shut while their lines are laid
        void ShowPanes(BusBodyDamage body)
        {
            var glazing = body.Glazing;
            for (int i = 0; i < BusGlazing.PaneCount; i++)
            {
                var stage = glazing.Exists(i) ? body.Pane(i) : PaneStage.Intact;
                if (stage == _stage[i]) continue;
                _stage[i] = stage;
                ClearPane(i);
                if (stage != PaneStage.Intact) BuildPane(glazing, i, stage);
            }

            bool screen = _stage[BusGlazing.Windscreen] == PaneStage.Shattered, rear = _stage[BusGlazing.RearWindow] == PaneStage.Shattered;
            foreach (var r in _screenGlass) if (r != null) r.enabled = !screen;
            foreach (var r in _rearGlass) if (r != null) r.enabled = !rear;
            for (int door = 0; door < 2; door++)
            {
                bool open = _stage[BusGlazing.DoorFront + door] == PaneStage.Shattered;
                foreach (var (drawn, slot, glass) in _doorGlass[door])
                {
                    if (drawn == null) continue;
                    var materials = drawn.sharedMaterials;
                    var wanted = open ? Gone() : glass;
                    if (wanted == null || materials[slot] == wanted) continue;
                    materials[slot] = wanted;
                    drawn.sharedMaterials = materials;
                }
            }
            for (int side = 0; side < 2; side++) OpenSide(glazing, side);
        }

        void BuildPane(BusGlazing glazing, int pane, PaneStage stage)
        {
            _random = new System.Random(4391 * (pane + 1));                  // the same break looks the same on every screen
            if (pane == BusGlazing.DoorFront || pane == BusGlazing.DoorMiddle)
            {
                var whole = PaneRect(glazing, pane);
                string leaf = pane == BusGlazing.DoorFront ? "door_front_leaf_" : "door_middle_leaf_";
                float half = whole.width / 2f - 0.02f;
                Crazing(pane, PaneWall(pane), new Rect(whole.center.x + 0.02f, whole.y, half, whole.height), stage, PartOf(leaf + "a"));
                Crazing(pane, PaneWall(pane), new Rect(whole.center.x - 0.02f - half, whole.y, half, whole.height), stage, PartOf(leaf + "b"));
                return;
            }
            Crazing(pane, PaneWall(pane), PaneRect(glazing, pane), stage, null);
        }

        // one sheet of glass: fine lines from where it was struck, or the teeth left in the frame
        void Crazing(int pane, in Wall wall, Rect glass, PaneStage stage, Transform on)
        {
            var lines = new Sheet();
            if (stage == PaneStage.Shattered) Teeth(lines, wall, glass);
            else
            {
                float u = glass.center.x + glass.width * Roll(-0.25f, 0.25f), v = glass.center.y + glass.height * Roll(-0.3f, 0.2f);
                float reach = Mathf.Min(glass.width, glass.height);
                if (stage == PaneStage.Chipped) Star(lines, wall, u, v, 0.07f, 7, 0.0025f, glass);
                else
                {
                    bool crazed = stage == PaneStage.Crazed;
                    Star(lines, wall, u, v, reach * (crazed ? 0.55f : 0.32f), crazed ? 13 : 9, crazed ? 0.0038f : 0.0032f, glass);
                    Star(lines, wall, u, v, reach * (crazed ? 0.15f : 0.08f), crazed ? 11 : 7, 0.0022f, glass);
                    if (crazed)
                    {
                        // cracks that have run on to the frame, and a second crazed patch
                        Line(lines, wall, u, v, glass.xMax, Roll(glass.yMin, glass.yMax), 0.0040f, 0.0015f, 0f);
                        Line(lines, wall, u, v, glass.xMin, Roll(glass.yMin, glass.yMax), 0.0040f, 0.0015f, 0f);
                        Line(lines, wall, u, v, Roll(glass.xMin, glass.xMax), glass.yMax, 0.0035f, 0.0015f, 0f);
                        Star(lines, wall, glass.center.x - glass.width * 0.28f, glass.center.y + glass.height * 0.2f, reach * 0.2f, 8, 0.0025f, glass);
                    }
                }
            }
            var go = MakeMesh(BodyPrefix + "pane_" + pane, lines, Crack, Fracture());
            if (on != null) go.transform.SetParent(on, true);
            (_paneBuilt[pane] ??= new List<GameObject>()).Add(go);
        }

        void Teeth(Sheet sheet, in Wall wall, Rect glass)
        {
            var corners = new[] { new Vector2(glass.xMin, glass.yMin), new Vector2(glass.xMax, glass.yMin), new Vector2(glass.xMax, glass.yMax), new Vector2(glass.xMin, glass.yMax) };
            var middle = glass.center;
            for (int edge = 0; edge < 4; edge++)
            {
                Vector2 from = corners[edge], to = corners[(edge + 1) % 4], along = to - from;
                var inward = new Vector2(-along.y, along.x).normalized;          // the corners run anticlockwise
                if (Vector2.Dot(inward, middle - from) < 0f) inward = -inward;
                int count = Mathf.Max(3, Mathf.RoundToInt(along.magnitude / 0.13f));
                for (int i = 0; i < count; i++)
                {
                    Vector2 a = from + along * ((float)i / count), b = from + along * ((i + Roll(0.7f, 1f)) / count);
                    float deep = Roll(0f, 1f);
                    var tip = (a + b) * 0.5f + inward * (0.02f + 0.14f * deep * deep) + along.normalized * Roll(-0.04f, 0.04f);
                    tip = new Vector2(Mathf.Clamp(tip.x, glass.xMin, glass.xMax), Mathf.Clamp(tip.y, glass.yMin, glass.yMax));
                    sheet.Tri(wall.At(a.x, a.y), wall.At(b.x, b.y), wall.At(tip.x, tip.y));
                }
            }
        }

        // a side's windows are one mesh in the model: with a hole among them it is switched off and the whole panes drawn one by one
        void OpenSide(BusGlazing glazing, int side)
        {
            var spans = side == 0 ? glazing.Left : glazing.Right;
            int first = side == 0 ? BusGlazing.FirstLeft : BusGlazing.FirstRight, holes = 0;
            for (int i = 0; i < spans.Length; i++) if (_stage[first + i] == PaneStage.Shattered) holes |= 1 << i;
            if (holes == _openSide[side]) return;
            _openSide[side] = holes;
            foreach (var go in _wholeSide[side]) Bin(go);
            _wholeSide[side].Clear();
            foreach (var r in _sideGlass[side]) if (r != null) r.enabled = holes == 0;
            if (holes == 0 || _sideGlass[side].Count == 0) return;
            var material = _sideGlass[side][0].sharedMaterial;
            var sheet = new Sheet();
            var wall = Flank(side == 0 ? -1f : 1f, _w - 0.070f);
            for (int i = 0; i < spans.Length; i++)
            {
                if ((holes & (1 << i)) != 0) continue;
                var r = PaneRect(glazing, first + i);
                sheet.Quad(wall.At(r.xMin, r.yMin), wall.At(r.xMax, r.yMin), wall.At(r.xMax, r.yMax), wall.At(r.xMin, r.yMax));
            }
            if (sheet.Points.Count == 0) return;
            _wholeSide[side].Add(MakeMesh(BodyPrefix + "whole_side", sheet, Color.white, material, false));
        }

        Material Gone()
        {
            if (_gone != null) return _gone;
            var shader = Resources.Load<Shader>("TTGlassGone");
            if (shader != null) _gone = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            return _gone;
        }

        void ClearPane(int pane)
        {
            var list = _paneBuilt[pane];
            if (list == null) return;
            foreach (var go in list) Bin(go);
            list.Clear();
        }

        // ------------------------------------------------------------ torn off

        // after the damage meshes are built: what hangs on a torn-off part goes with it
        void ShowDetached(BusBodyDamage body, bool news)
        {
            for (int i = 0; i < Detachable.Length; i++)
            {
                bool off = body.Detached(Detachable[i]);
                if (off && !_off[i] && news) Drop(DetachableParts[i]);
                _off[i] = off;
                foreach (var r in _hidden[i]) if (r != null) r.enabled = true;
                _hidden[i].Clear();
                if (!off || !_moved.TryGetValue(DetachableParts[i], out var parts)) continue;
                foreach (var m in parts)
                {
                    if (m.Part == null) continue;
                    foreach (var r in m.Part.GetComponentsInChildren<Renderer>(true))
                        if (r.enabled) { r.enabled = false; _hidden[i].Add(r); }
                }
            }
        }

        // a copy of the part falls to the road and lies there for a while
        void Drop(string name)
        {
            if (!Application.isPlaying || !_moved.TryGetValue(name, out var parts)) return;
            Transform part = null;
            foreach (var m in parts)
                if (m.Part != null && (part == null || m.Part.name == name)) part = m.Part;
            if (part == null) return;
            var copy = UnityEngine.Object.Instantiate(part.gameObject, part.position, part.rotation);
            copy.name = BodyPrefix + "loose_" + name;
            copy.transform.localScale = part.lossyScale;
            if (_root.parent != null) copy.transform.SetParent(_root.parent, true);
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
            // the damage meshes on it share their data with the bus's own, which may be rebuilt under it: the bare part falls
            foreach (var t in copy.GetComponentsInChildren<Transform>(true))
                if (t != copy.transform && t.name.StartsWith(BodyPrefix, StringComparison.Ordinal)) UnityEngine.Object.Destroy(t.gameObject);
            LooseBusPart.Add(copy, _root.TransformDirection(new Vector3(part.localPosition.x < 0f ? -1f : 1f, 0.5f, 0f)) * 1.5f, _root.position.y + 0.12f);
        }

        void DropGlass()
        {
            for (int i = 0; i < BusGlazing.PaneCount; i++) { ClearPane(i); _stage[i] = PaneStage.Intact; }
            for (int side = 0; side < 2; side++)
            {
                foreach (var go in _wholeSide[side]) Bin(go);
                _wholeSide[side].Clear(); _openSide[side] = 0;
                foreach (var r in _sideGlass[side]) if (r != null) r.enabled = true;
            }
            foreach (var r in _screenGlass) if (r != null) r.enabled = true;
            foreach (var r in _rearGlass) if (r != null) r.enabled = true;
            foreach (var door in _doorGlass)
                foreach (var (drawn, slot, glass) in door)
                {
                    if (drawn == null) continue;
                    var materials = drawn.sharedMaterials;
                    if (materials[slot] == glass) continue;
                    materials[slot] = glass;
                    drawn.sharedMaterials = materials;
                }
            for (int i = 0; i < _off.Length; i++)
            {
                _off[i] = false;
                foreach (var r in _hidden[i]) if (r != null) r.enabled = true;
                _hidden[i].Clear();
            }
            if (_gone != null) UnityEngine.Object.DestroyImmediate(_gone);
            _gone = null;
        }
    }

    /// <summary>A bumper or a mirror lying in the road: falls, bounces, rests and is cleared away. Moved here, not by PhysX.</summary>
    public sealed class LooseBusPart : MonoBehaviour
    {
        public const float LifeSeconds = 45f;
        Fragment _motion;
        Vector3 _spin;
        float _floor, _age;

        public static void Add(GameObject part, Vector3 push, float floorY)
        {
            var loose = part.AddComponent<LooseBusPart>();
            var at = part.transform.position;
            loose._motion = new Fragment { X = at.x, Y = at.y, Z = at.z, Vx = push.x, Vy = push.y, Vz = push.z };
            loose._spin = new Vector3(120f, 60f, 200f);
            loose._floor = floorY;
        }

        void Update()
        {
            _age += Time.deltaTime;
            if (_age > LifeSeconds) { Destroy(gameObject); return; }
            if (_motion.Resting) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _motion.Step(dt, _floor);
            var at = new Vector3(_motion.X, _motion.Y, _motion.Z);
            transform.position = at;
            if (!_motion.Resting) transform.Rotate(_spin * dt, Space.World);
        }
    }
}
