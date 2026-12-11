using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Draws the crew from the ShiftView: a figure in the colour of their station, with the station number over the head and a
    /// ring on the floor (bigger for yourself), so colour is never the only cue. Presentation only. The figure is the passenger
    /// rig, which is a placeholder until crew models exist.
    /// </summary>
    public sealed class CrewFigures
    {
        public sealed class Body
        {
            public Transform Root; public PassengerFigure Figure; public TextMesh Tag; public Transform Ring;
            public StationId? Station; internal Renderer RingRenderer;
        }

        static readonly Color Nobody = new Color(0.55f, 0.55f, 0.58f);

        readonly Dictionary<ulong, Body> _bodies = new Dictionary<ulong, Body>();
        readonly List<ulong> _gone = new List<ulong>();
        readonly GameObject _model; readonly CrewWorld _world; readonly Material _ringMaterial;
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();

        public CrewFigures(GameObject model, CrewWorld world, Material ringMaterial) { _model = model; _world = world; _ringMaterial = ringMaterial; }

        public Body Of(PlayerId player) => _bodies.TryGetValue(player.Value, out var b) ? b : null;
        public int Count => _bodies.Count;

        public static Color ColourOf(StationId? station)
        {
            if (!station.HasValue) return Nobody;
            uint c = ShiftHud.RoleColours[System.Array.IndexOf(ShiftHud.Order, station.Value)];
            return new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
        }

        static string NumberOf(StationId? station) => station.HasValue ? (System.Array.IndexOf(ShiftHud.Order, station.Value) + 1).ToString() : "-";

        public void Tick(float dt, ShiftView view, Transform bus, PlayerId me, bool hideMine, Camera camera)
        {
            foreach (var s in view.Crew)
            {
                if (!_bodies.TryGetValue(s.Player, out var b) || b.Root == null) _bodies[s.Player] = b = Make(s, bus);
                Move(b, s, dt);
                StationId? station = null;
                for (int i = 0; i < view.Operators.Length; i++) if (view.Operators[i] == s.Player) station = (StationId)i;
                if (station != b.Station || b.Tag.text.Length == 0) Wear(b, station);
                b.Figure.Tick(dt);
                b.Figure.Set(s.Moving ? PassengerPose.walk : station == StationId.Driver ? PassengerPose.sit_idle : station.HasValue ? PassengerPose.idle_hold_rail : PassengerPose.idle);
                bool mine = s.Player == me.Value;
                b.Ring.localScale = mine ? new Vector3(0.62f, 0.012f, 0.62f) : new Vector3(0.44f, 0.01f, 0.44f);
                bool shown = !(mine && hideMine);
                if (b.Figure.gameObject.activeSelf != shown) { b.Figure.gameObject.SetActive(shown); b.Tag.gameObject.SetActive(shown); }
                if (camera != null) b.Tag.transform.rotation = camera.transform.rotation;
            }
            _gone.Clear();
            foreach (var pair in _bodies) { bool here = false; foreach (var s in view.Crew) if (s.Player == pair.Key) here = true; if (!here) _gone.Add(pair.Key); }
            foreach (var key in _gone) { if (_bodies[key].Root != null) Object.Destroy(_bodies[key].Root.gameObject); _bodies.Remove(key); }
        }

        Body Make(in CrewSight s, Transform bus)
        {
            var root = new GameObject("Crew" + s.Player).transform; root.SetParent(bus, false);
            var figure = RouteScenery.Spawn(_model, Vector3.zero, Quaternion.identity, root).GetComponent<PassengerFigure>();
            figure.transform.localPosition = Vector3.zero; figure.transform.localRotation = Quaternion.identity;
            figure.Dress((int)(s.Player % 4));

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder); ring.name = "Ring";
            var collider = ring.GetComponent<Collider>(); collider.enabled = false; Object.Destroy(collider);
            ring.transform.SetParent(root, false); ring.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            var renderer = ring.GetComponent<Renderer>(); if (_ringMaterial != null) renderer.sharedMaterial = _ringMaterial;

            var tag = new GameObject("Number").AddComponent<TextMesh>(); tag.transform.SetParent(root, false);
            tag.transform.localPosition = new Vector3(0f, 2.05f, 0f);
            tag.anchor = TextAnchor.MiddleCenter; tag.alignment = TextAlignment.Center; tag.fontSize = 64; tag.characterSize = 0.06f; tag.fontStyle = FontStyle.Bold;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); tag.font = font; tag.GetComponent<MeshRenderer>().sharedMaterial = font.material;

            root.localPosition = new Vector3(s.X, Height(s), s.Z); root.localRotation = Quaternion.Euler(0f, s.Yaw, 0f);
            return new Body { Root = root, Figure = figure, Tag = tag, Ring = ring.transform, RingRenderer = renderer };
        }

        float Height(in CrewSight s) => _world.FeetY(new CrewState { Level = s.Level, X = s.X, Z = s.Z });

        void Move(Body b, in CrewSight s, float dt)
        {
            var want = new Vector3(s.X, Height(s), s.Z);
            var now = b.Root.localPosition;
            // a climb or a recovery is a jump, walking is eased between messages
            bool jump = (want - now).sqrMagnitude > 1f;
            b.Root.localPosition = jump ? want : Vector3.Lerp(now, want, 1f - Mathf.Exp(-20f * dt));
            b.Root.localRotation = Quaternion.Slerp(b.Root.localRotation, Quaternion.Euler(0f, s.Yaw, 0f), 1f - Mathf.Exp(-12f * dt));
        }

        void Wear(Body b, StationId? station)
        {
            b.Station = station;
            var colour = ColourOf(station);
            _block.Clear(); _block.SetColor("_BaseColor", colour);
            if (b.Figure.Body != null) foreach (var r in b.Figure.Body) if (r != null) r.SetPropertyBlock(_block);
            b.RingRenderer.SetPropertyBlock(_block);
            b.Tag.text = NumberOf(station); b.Tag.color = colour;
        }
    }
}
