using System;
using System.Collections.Generic;
using TerribleTransit.Audio;
using TerribleTransit.Glass;
using TerribleTransit.Traffic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Street glass that breaks: the glass of a bus-stop shelter when the bus reaches it, and the windows of traffic
    /// vehicles the bus hits. The bus's own glass is not here. A played game has it, automated runs do not.
    /// </summary>
    public sealed partial class DemoGame
    {
        public bool GlassOn { get => _glassOn ?? !Unattended; set => _glassOn = value; }
        bool? _glassOn;
        public GlassShards Shards { get; private set; }
        public int SheltersBroken { get; private set; }
        public int VehicleWindowsBroken { get; private set; }

        // modelled, not measured: slower than this nothing breaks; the margin stands for the mirrors
        const float GlassBreakMps = 2f, GlassMarginM = 0.3f, ShelterPaneM = 3.8f;

        /// <summary>One stop's shelter: the material slots that are its glass, and the box they fill.</summary>
        sealed class Shelter
        {
            public readonly List<(Renderer drawn, int slot, Material glass)> Slots = new List<(Renderer, int, Material)>();
            public GlassMath.Rect Ground;
            public float MiddleY, Height;
            public bool Broken;
        }

        readonly List<Shelter> _shelters = new List<Shelter>();
        readonly HashSet<int> _glassCars = new HashSet<int>();
        GameObject _glassWorld, _glassStreet;
        Material _glassGone;
        float _glassSpeed;

        void TickGlass()
        {
            if (!GlassOn) { ForgetGlass(); return; }
            if (_world == null || _street == null || BusVisual == null || OnTitle) return;
            if (Shards == null) Shards = GlassShards.Create(transform);
            if (_glassWorld != _world || _glassStreet != _street) FindShelters();
            // a solid shelter stops a free-driving bus at once, so the speed it came with is remembered for a moment
            _glassSpeed = Mathf.Max(Mathf.Abs(View.SpeedKph) / 3.6f, _glassSpeed - 8f * Time.deltaTime);
            if (_glassSpeed < GlassBreakMps || !_street.activeInHierarchy) return;
            var at = BusVisual.position;
            var forward = BusVisual.forward;
            var bus = new GlassMath.Rect(at.x, at.z, forward.x, forward.z, CrewWorld.Layout.halfLength, RoamHalfWidthM);
            foreach (var shelter in _shelters)
                if (!shelter.Broken && GlassMath.Overlap(bus, shelter.Ground, GlassMarginM)) BreakShelter(shelter, at, forward);
        }

        void BreakShelter(Shelter shelter, Vector3 busAt, Vector3 busForward)
        {
            shelter.Broken = true;
            foreach (var (drawn, slot, _) in shelter.Slots) Put(drawn, slot, _glassGone);

            // the pieces fly from the side of the shelter's glass that looks at the bus
            var g = shelter.Ground;
            var along = new Vector3(g.Fx, 0f, g.Fz);
            var across = new Vector3(-g.Fz, 0f, g.Fx);
            var centre = new Vector3(g.X, shelter.MiddleY, g.Z);
            var to = busAt - centre; to.y = 0f;
            float u = Vector3.Dot(to, along), v = Vector3.Dot(to, across);
            bool end = Mathf.Abs(u) * g.HalfWidth > Mathf.Abs(v) * g.HalfLength;
            var normal = end ? along * Mathf.Sign(u) : across * Mathf.Sign(v);
            var tangent = end ? across : along;
            float half = end ? g.HalfWidth : g.HalfLength, width = Mathf.Min(half * 2f, ShelterPaneM);
            float slide = Mathf.Clamp(end ? v : u, width * 0.5f - half, half - width * 0.5f);
            centre += normal * (end ? g.HalfLength : g.HalfWidth) + tangent * slide;
            float floor = _city != null ? _city.Ground.Height(centre.x, centre.z) : shelter.MiddleY - shelter.Height * 0.5f - 0.3f;
            Smash(centre, Quaternion.LookRotation(normal), new Vector2(width, shelter.Height), busForward * (_glassSpeed * 0.35f), floor);
            SheltersBroken++;
            Notice = _loc.T("glass.shelter_broken"); _noticeFor = NoticeSeconds;
        }

        static void Put(Renderer drawn, int slot, Material material)
        {
            if (drawn == null) return;
            var materials = drawn.sharedMaterials;
            materials[slot] = material;
            drawn.sharedMaterials = materials;
        }

        /// <summary>The bus hit a traffic vehicle: the windows on the side that was hit break, once for each vehicle.</summary>
        public void GlassTrafficHit(in BusContact hit)
        {
            if (!GlassOn || Shards == null || Traffic == null || hit.ClosingSpeed < GlassBreakMps || _glassCars.Contains(hit.VehicleId)) return;
            Vehicle struck = null;
            foreach (var v in Traffic.Sim.Vehicles) if (v.Id == hit.VehicleId) { struck = v; break; }
            if (struck == null) return;
            var place = RouteScenery.Point(_route, struck.S, struck.X, 0f, out _);
            Transform car = null;
            float best = 1f;
            foreach (Transform child in Traffic.transform)
            {
                if (!child.name.StartsWith("Traffic_", StringComparison.Ordinal)) continue;
                var off = child.position - place; off.y = 0f;
                if (off.sqrMagnitude < best) { best = off.sqrMagnitude; car = child; }
            }
            if (car == null) return;

            // the face of the vehicle that looks at the nearest point of the bus
            var near = BusVisual.InverseTransformPoint(car.position);
            near.x = Mathf.Clamp(near.x, -RoamHalfWidthM, RoamHalfWidthM);
            near.z = Mathf.Clamp(near.z, -CrewWorld.Layout.halfLength, CrewWorld.Layout.halfLength);
            var from = car.InverseTransformPoint(BusVisual.TransformPoint(near));
            var spec = struck.Spec;
            bool endOn = Mathf.Abs(from.z) / spec.Length > Mathf.Abs(from.x) / spec.Width;
            var face = endOn ? new Vector3(0f, 0f, from.z < 0f ? -1f : 1f) : new Vector3(from.x < 0f ? -1f : 1f, 0f, 0f);
            var outward = car.TransformDirection(face);
            var push = outward * 1.5f + BusVisual.forward * (_glassSpeed * 0.3f);
            var facing = Quaternion.LookRotation(outward);

            bool boxGlass = false, broke = false;
            foreach (var drawn in car.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!IsTrafficGlass(drawn.sharedMaterial)) continue;
                boxGlass = true;
                var size = drawn.transform.localScale;                      // TrafficView's glass is a scaled cube
                if (size.z < 0.2f && !(endOn && face.z > 0f)) continue;     // a windscreen only breaks from the front
                var centre = drawn.transform.position + car.TransformVector(Vector3.Scale(face, size) * 0.5f);
                drawn.sharedMaterial = Shards.Hole;
                Smash(centre, facing, new Vector2(endOn ? size.x : size.z, size.y), push, car.position.y);
                broke = true;
            }
            if (!boxGlass)
            {
                // a town car model has no separate glass: only the pieces fly, from about where its window is
                var centre = car.position + Vector3.up * (spec.Height * 0.72f) + outward * (endOn ? spec.Length * 0.25f : spec.Width * 0.5f);
                Smash(centre, facing, new Vector2(endOn ? spec.Width * 0.75f : spec.Length * 0.4f, 0.45f), push, car.position.y);
                broke = true;
            }
            if (!broke) return;
            _glassCars.Add(hit.VehicleId);
            VehicleWindowsBroken++;
        }

        static bool IsTrafficGlass(Material material)
        {
            if (material == null || !material.HasProperty("_BaseColor")) return false;
            var c = material.GetColor("_BaseColor");
            return Mathf.Abs(c.r - 0.12f) < 0.01f && Mathf.Abs(c.g - 0.17f) < 0.01f && Mathf.Abs(c.b - 0.22f) < 0.01f;
        }

        void Smash(Vector3 centre, Quaternion facing, Vector2 size, Vector3 push, float floor)
        {
            Shards.Volume = Audio == null || Audio.Paused ? 0f : Audio.Volume(AudioBusId.Sfx) * Audio.Volume(AudioBusId.Master);
            Shards.Burst(centre, facing, size, push, floor);
        }

        // a new shift or street: the glass is whole again and the litter is gone
        void FindShelters()
        {
            MendShelters();
            _shelters.Clear(); _glassCars.Clear(); _glassSpeed = 0f;
            Shards.Clear();
            _glassWorld = _world; _glassStreet = _street;
            if (_glassGone == null)
                _glassGone = new Material(Resources.Load<Shader>("TTGlassGone")) { hideFlags = HideFlags.HideAndDontSave };
            AddShelters(_street.transform);
            var scenarioStops = _world.transform.Find(ScenarioStops.RootName);
            if (scenarioStops != null) AddShelters(scenarioStops);
        }

        // the glass is the material slots named tt_glass (the city's stop) or tt_shelter_glass, under one stop model
        void AddShelters(Transform root)
        {
            var found = new Dictionary<Transform, Shelter>();
            foreach (var drawn in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = drawn.sharedMaterials;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    var glass = materials[slot];
                    if (glass == null || !(glass.name.StartsWith("tt_glass", StringComparison.Ordinal) || glass.name.StartsWith("tt_shelter_glass", StringComparison.Ordinal))) continue;
                    var stop = drawn.transform;
                    while (stop != root && !(stop.name == "bus_shelter" || (BusStopPrefab != null && stop.name == BusStopPrefab.name))) stop = stop.parent;
                    if (stop == root || !drawn.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) continue;
                    bool first = !found.TryGetValue(stop, out var shelter);
                    if (first) found[stop] = shelter = new Shelter();
                    shelter.Slots.Add((drawn, slot, glass));
                    if (first) Measure(shelter, drawn.transform, filter.sharedMesh, slot);
                }
            }
            _shelters.AddRange(found.Values);
        }

        static void Measure(Shelter shelter, Transform t, Mesh mesh, int slot)
        {
            var bounds = slot < mesh.subMeshCount ? mesh.GetSubMesh(slot).bounds : mesh.bounds;
            if (bounds.size == Vector3.zero) bounds = mesh.bounds;
            var axes = new[] { t.TransformVector(bounds.size.x, 0f, 0f), t.TransformVector(0f, bounds.size.y, 0f), t.TransformVector(0f, 0f, bounds.size.z) };
            // the axis nearest to upright is the height; of the other two the longer is the length
            int up = 0;
            for (int i = 1; i < 3; i++)
                if (Mathf.Abs(axes[i].normalized.y) > Mathf.Abs(axes[up].normalized.y)) up = i;
            Vector3 wide = axes[(up + 1) % 3], deep = axes[(up + 2) % 3];
            if (deep.sqrMagnitude > wide.sqrMagnitude) { var swap = wide; wide = deep; deep = swap; }
            var centre = t.TransformPoint(bounds.center);
            shelter.MiddleY = centre.y;
            shelter.Height = axes[up].magnitude;
            shelter.Ground = new GlassMath.Rect(centre.x, centre.z, wide.x, wide.z, wide.magnitude * 0.5f, deep.magnitude * 0.5f);
        }

        void MendShelters()
        {
            foreach (var shelter in _shelters)
                if (shelter.Broken)
                    foreach (var (drawn, slot, glass) in shelter.Slots) Put(drawn, slot, glass);
        }

        void ForgetGlass()
        {
            if (Shards == null) return;
            MendShelters();
            _shelters.Clear(); _glassCars.Clear();
            _glassWorld = _glassStreet = null;
            Destroy(Shards.gameObject);
            Shards = null;
        }
    }
}
