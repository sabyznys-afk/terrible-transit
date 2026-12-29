using System;
using System.Collections.Generic;
using TerribleTransit.WN;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The depot as one indoor garage hall (G08): 60 x 30 m, 9 m to the roof, roller doors in the north wall, parked buses in five
    /// bays, the carrier desk (route and bus screens) and the dispatch window by the south wall, the crew board on the west wall.
    /// Plan() is the walkable layout (pure, shared by host and clients); Build() makes the scene from it; SetIndoor() turns the
    /// outdoors off while the player is inside and back on after. Positions are world metres. See Documentation/DEPOT.md.
    /// </summary>
    public sealed class DepotHall
    {
        public const float Width = 60f, Depth = 30f, Ceiling = 9f, Floor = 0.12f, Wall = 0.4f, EyeHeight = 1.62f;
        /// <summary>The hall stands in the city's Vozovna zone (Masterplan x -178..-22, z -80..106); the city is hidden while inside.</summary>
        public const float CentreX = -100f, MinZ = -70f;
        public const int MaxLights = 6;
        public const float BayZ = 20f, BusLength = 12.4f, BusWidth = 2.6f, DoorWidth = 6f, DoorHeight = 6.5f, IndoorFarPlane = 160f;
        public static readonly float[] BayX = { -20f, -10f, 0f, 10f, 20f };   // one bay for every bus of the catalogue

        public Transform Root { get; private set; }
        /// <summary>The inside of the hall, floor to roof.</summary>
        public Bounds Bounds { get; private set; }
        public Bounds Desk { get; private set; }
        /// <summary>The parked buses (footprint to roof height); a walker cannot enter these.</summary>
        public IReadOnlyList<Bounds> Buses => _buses;
        public int LightCount { get; private set; }
        public int DrawGroups { get; private set; }
        public bool Inside { get; private set; }
        public TextMesh RouteText { get; private set; }
        public TextMesh FuelText { get; private set; }
        public TextMesh SuppliesText { get; private set; }
        public TextMesh ChargerText { get; private set; }
        public TextMesh BusText { get; private set; }
        public TextMesh DispatchText { get; private set; }
        public TextMesh CrewText { get; private set; }

        readonly List<Bounds> _buses = new List<Bounds>();
        readonly List<int> _busOfBay = new List<int>();
        TextMesh _chosenTag;
        Transform _dry;

        // ------------------------------------------------------------ the plan
        static float LengthOf(DepotBus bus) => BusLength * (bus != null && bus.BodyScaleZ > 0f ? bus.BodyScaleZ : 1f);

        /// <summary>The bus shown in a bay: the catalogue in order, repeated if it is shorter than the bays.</summary>
        public static int BusInBay(int bay, int busCount) => busCount <= 0 ? -1 : bay % busCount;

        /// <summary>Where the parked bus of a bay stands (centre on the floor) and its length; noses aligned towards the doors.</summary>
        public static (float x, float z, float length) BayBus(int bay, DepotBus bus, float cx = CentreX, float z0 = MinZ)
        {
            float len = LengthOf(bus);
            return (cx + BayX[bay], z0 + BayZ + (BusLength - len) * 0.5f, len);
        }

        /// <summary>The walkable hall: walls, the use places and the obstacles. Host and clients get the same one from the same catalogue.</summary>
        public static DepotWorld Plan(IReadOnlyList<DepotBus> buses, float cx = CentreX, float z0 = MinZ)
        {
            var w = new DepotWorld(cx - Width * 0.5f, z0, cx + Width * 0.5f, z0 + Depth);
            // the carrier desk: route screen on the left, bus screen on the right, both read facing south
            w.AddSpot(DepotSpotKind.RouteBoard, cx - 15f, z0 + 5.4f, 1.9f, 180f);
            w.AddSpot(DepotSpotKind.BusBay, cx - 9f, z0 + 5.4f, 1.9f, 180f);
            w.AddSpot(DepotSpotKind.Dispatch, cx + 12f, z0 + 5.4f, 1.9f, 180f);
            w.AddSpot(DepotSpotKind.CrewBoard, cx - 26.6f, z0 + 12f, 2.2f, -90f);
            // the three jobs on the bus, along the south wall (DR-0025)
            w.AddSpot(DepotSpotKind.Fuel, cx - 2f, z0 + 5.4f, 1.9f, 180f);
            w.AddSpot(DepotSpotKind.Supplies, cx + 4f, z0 + 5.4f, 1.9f, 180f);
            w.AddSpot(DepotSpotKind.Charger, cx + 19f, z0 + 5.4f, 1.9f, 180f);
            w.AddBox(cx - 2f, z0 + 3.2f, 1.4f, 1.0f);               // fuel pump
            w.AddBox(cx + 4f, z0 + 3.2f, 2.6f, 1.0f);               // supplies shelf
            w.AddBox(cx + 19f, z0 + 3.2f, 1.2f, 1.0f);              // charger
            w.AddBox(cx - 12f, z0 + 3.2f, 10.4f, 1.4f);             // desk
            w.AddBox(cx + 12f, z0 + 3.0f, 3.4f, 1.8f);              // dispatch window
            w.AddBox(cx - 29.3f, z0 + 12f, 0.8f, 3.8f);             // crew board
            int count = buses != null ? buses.Count : 0;
            for (int b = 0; b < BayX.Length; b++)
            {
                var bus = count > 0 ? buses[BusInBay(b, count)] : null;
                var at = BayBus(b, bus, cx, z0);
                w.AddBox(at.x, at.z, BusWidth + 0.3f, at.length + 0.3f);
            }
            foreach (float px in Pillars) { w.AddBox(cx + px, z0 + 12f, 0.7f, 0.7f); }
            foreach (float px in DoorPillars) { w.AddBox(cx + px, z0 + 27.5f, 0.7f, 0.7f); }
            w.AddBox(cx + 28.9f, z0 + 9f, 1.1f, 3.5f);              // tool racks
            w.AddBox(cx + 28.9f, z0 + 17f, 1.1f, 3.5f);
            w.AddBox(cx + 26.5f, z0 + 25f, 2.8f, 2.8f);             // barrels
            w.AddBox(cx - 26.5f, z0 + 25f, 2.9f, 2.9f);             // crates
            w.AddBox(cx + 25.5f, z0 + 4f, 2.8f, 1.8f);              // cable reels
            w.AddBox(cx - 27f, z0 + 4.5f, 1.8f, 1.8f);              // tyres
            return w;
        }

        static readonly float[] Pillars = { -24f, -12f, 0f, 12f, 24f };
        static readonly float[] DoorPillars = { -15f, -5f, 5f, 15f };          // between the roller doors

        // ------------------------------------------------------------ the scene
        static readonly Color Concrete = new Color(0.55f, 0.56f, 0.57f), WallPaint = new Color(0.84f, 0.81f, 0.74f), Dado = new Color(0.24f, 0.44f, 0.38f),
            Steel = new Color(0.30f, 0.34f, 0.38f), Yellow = new Color(0.98f, 0.78f, 0.22f), White = new Color(0.94f, 0.94f, 0.90f),
            Roof = new Color(0.36f, 0.38f, 0.41f), Skylight = new Color(0.82f, 0.90f, 0.98f), Door = new Color(0.63f, 0.67f, 0.71f),
            DoorSlat = new Color(0.50f, 0.54f, 0.58f), Wood = new Color(0.56f, 0.37f, 0.22f), Board = new Color(0.10f, 0.20f, 0.27f),
            Red = new Color(0.76f, 0.20f, 0.15f), Blue = new Color(0.18f, 0.36f, 0.66f), Crate = new Color(0.71f, 0.53f, 0.31f),
            Strip = new Color(1f, 0.97f, 0.86f), Rubber = new Color(0.12f, 0.12f, 0.13f), BusPaint = new Color(0.93f, 0.55f, 0.16f), Glass = new Color(0.16f, 0.22f, 0.27f);

        /// <summary>A bus type's own model (set before Build); without one the city model stands in.</summary>
        public Func<TerribleTransit.Contracts.BusType, GameObject> OwnModel;

        /// <summary>Builds the hall under the parent from the plan's numbers. The bus prefab may be null (a block stands in).</summary>
        public void Build(Transform parent, IReadOnlyList<DepotBus> buses, Material material, GameObject busPrefab, Func<string, string> t, float cx = CentreX, float z0 = MinZ)
        {
            Root = new GameObject("DepotHall").transform; Root.SetParent(parent, false);
            if (material == null)
            {
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube); material = probe.GetComponent<Renderer>().sharedMaterial;
                UnityEngine.Object.Destroy(probe);
            }
            float f = Floor, zc = z0 + Depth * 0.5f;
            Bounds = new Bounds(new Vector3(cx, f + Ceiling * 0.5f, zc), new Vector3(Width, Ceiling, Depth));
            var m = new DepotHallMesh();

            // floor, walls, the green dado
            m.Box(new Vector3(cx, f * 0.5f, zc), new Vector3(Width, f, Depth), Concrete);
            float wallH = Ceiling + f + 0.4f, wallY = wallH * 0.5f;
            m.Box(new Vector3(cx, wallY, z0 - Wall * 0.5f), new Vector3(Width + 2f * Wall, wallH, Wall), WallPaint);
            m.Box(new Vector3(cx - Width * 0.5f - Wall * 0.5f, wallY, zc), new Vector3(Wall, wallH, Depth), WallPaint);
            m.Box(new Vector3(cx + Width * 0.5f + Wall * 0.5f, wallY, zc), new Vector3(Wall, wallH, Depth), WallPaint);
            m.Box(new Vector3(cx, f + 0.6f, z0 + 0.03f), new Vector3(Width, 1.2f, 0.06f), Dado);
            m.Box(new Vector3(cx - Width * 0.5f + 0.03f, f + 0.6f, zc), new Vector3(0.06f, 1.2f, Depth), Dado);
            m.Box(new Vector3(cx + Width * 0.5f - 0.03f, f + 0.6f, zc), new Vector3(0.06f, 1.2f, Depth), Dado);

            // north wall with a roller door, one behind each bay
            float zn = z0 + Depth + Wall * 0.5f, left = -Width * 0.5f - Wall;
            foreach (float bx in BayX)
            {
                float a = bx - DoorWidth * 0.5f;
                if (a > left) m.Box(new Vector3(cx + (left + a) * 0.5f, wallY, zn), new Vector3(a - left, wallH, Wall), WallPaint);
                left = bx + DoorWidth * 0.5f;
                float lintel = wallH - (f + DoorHeight);
                m.Box(new Vector3(cx + bx, f + DoorHeight + lintel * 0.5f, zn), new Vector3(DoorWidth, lintel, Wall), WallPaint);
                m.Box(new Vector3(cx + bx, f + DoorHeight * 0.5f, zn + 0.05f), new Vector3(DoorWidth, DoorHeight, 0.12f), Door);
                for (float y = 0.4f; y < DoorHeight; y += 0.5f) m.Box(new Vector3(cx + bx, f + y, zn - 0.03f), new Vector3(DoorWidth - 0.1f, 0.06f, 0.06f), DoorSlat);
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Box(new Vector3(cx + bx + s * (DoorWidth * 0.5f + 0.15f), f + DoorHeight * 0.5f, zn - 0.3f), new Vector3(0.3f, DoorHeight, 0.3f), Yellow);
                    for (float y = 0.3f; y < 1.6f; y += 0.6f) m.Box(new Vector3(cx + bx + s * (DoorWidth * 0.5f + 0.15f), f + y, zn - 0.3f), new Vector3(0.32f, 0.3f, 0.32f), Rubber);
                }
                m.Box(new Vector3(cx + bx, f + 0.06f, zn - 0.25f), new Vector3(DoorWidth, 0.12f, 0.25f), Rubber);   // door seal
            }
            float right = Width * 0.5f + Wall;
            m.Box(new Vector3(cx + (left + right) * 0.5f, wallY, zn), new Vector3(right - left, wallH, Wall), WallPaint);

            // roof, skylights, trusses, purlins, strip lights
            m.Box(new Vector3(cx, f + Ceiling + 0.15f, zc), new Vector3(Width + 2f * Wall, 0.3f, Depth + 2f * Wall), Roof);
            for (int s = 0; s < 3; s++) m.Box(new Vector3(cx, f + Ceiling - 0.02f, z0 + 7.5f + s * 7.5f), new Vector3(Width - 12f, 0.04f, 2.2f), Skylight);
            for (float tx = -24f; tx <= 24f; tx += 12f)
            {
                m.Box(new Vector3(cx + tx, f + 7.6f, zc), new Vector3(0.25f, 0.25f, Depth), Steel);
                m.Box(new Vector3(cx + tx, f + 8.8f, zc), new Vector3(0.25f, 0.25f, Depth), Steel);
                for (float tz = 0f; tz <= Depth; tz += 3f) m.Box(new Vector3(cx + tx, f + 8.2f, z0 + tz), new Vector3(0.14f, 1.2f, 0.14f), Steel);
                const float diag = 3.231f, angle = 21.8f;
                for (int k = 0; k < 10; k++)
                    m.Box(new Vector3(cx + tx, f + 8.2f, z0 + 1.5f + 3f * k), new Vector3(0.1f, 0.1f, diag), Quaternion.Euler(k % 2 == 0 ? angle : -angle, 0f, 0f), Steel);
            }
            for (float pz = 2.5f; pz < Depth; pz += 5f) m.Box(new Vector3(cx, f + 8.95f, z0 + pz), new Vector3(Width, 0.15f, 0.15f), Steel);
            foreach (float bx in BayX)
                for (int s = 0; s < 2; s++) m.Box(new Vector3(cx + bx, f + 7.4f, z0 + 15f + s * 8f), new Vector3(0.3f, 0.08f, 5f), Strip);
            m.Box(new Vector3(cx - 12f, f + 7.4f, z0 + 4.5f), new Vector3(8f, 0.08f, 0.3f), Strip);
            m.Box(new Vector3(cx + 12f, f + 7.4f, z0 + 4.5f), new Vector3(4f, 0.08f, 0.3f), Strip);

            // pillars with a yellow foot
            foreach (float px in Pillars) Pillar(m, new Vector3(cx + px, 0f, z0 + 12f));
            foreach (float px in DoorPillars) Pillar(m, new Vector3(cx + px, 0f, z0 + 27.5f));

            // floor paint: bay outlines, a dashed lane, the walkway edge
            float py = f + 0.006f;
            foreach (float bx in BayX)
            {
                m.Box(new Vector3(cx + bx - 1.9f, py, z0 + 20.5f), new Vector3(0.12f, 0.012f, 14f), Yellow);
                m.Box(new Vector3(cx + bx + 1.9f, py, z0 + 20.5f), new Vector3(0.12f, 0.012f, 14f), Yellow);
                m.Box(new Vector3(cx + bx, py, z0 + 13.5f), new Vector3(3.92f, 0.012f, 0.12f), Yellow);
            }
            for (float lx = -27f; lx <= 27f; lx += 2f) m.Box(new Vector3(cx + lx, py, z0 + 10f), new Vector3(1f, 0.012f, 0.12f), White);
            m.Box(new Vector3(cx, py, z0 + 7.6f), new Vector3(Width - 4f, 0.012f, 0.1f), Yellow);

            // the carrier desk: counter, top, two screens on stands, the sign on the wall behind
            m.Box(new Vector3(cx - 12f, f + 0.55f, z0 + 3.2f), new Vector3(10f, 1.1f, 1.2f), Wood);
            m.Box(new Vector3(cx - 12f, f + 1.13f, z0 + 3.3f), new Vector3(10.4f, 0.06f, 1.4f), Steel);
            foreach (float sx in new[] { -15f, -9f })
            {
                m.Box(new Vector3(cx + sx, f + 1.35f, z0 + 3.1f), new Vector3(0.1f, 0.4f, 0.1f), Steel);
                m.Box(new Vector3(cx + sx, f + 1.9f, z0 + 3.1f), new Vector3(1.7f, 1.0f, 0.08f), Board);
            }
            m.Box(new Vector3(cx - 12f, f + 4.2f, z0 + 0.06f), new Vector3(8f, 1.2f, 0.1f), Board);
            Desk = new Bounds(new Vector3(cx - 12f, f + 1.25f, z0 + 3.2f), new Vector3(10.4f, 2.4f, 1.4f));
            // dispatch window
            m.Box(new Vector3(cx + 12f, f + 0.55f, z0 + 3.2f), new Vector3(3f, 1.1f, 1.2f), Steel);
            m.Box(new Vector3(cx + 12f, f + 1.6f, z0 + 2.3f), new Vector3(3.4f, 3.2f, 0.12f), Board);
            m.Box(new Vector3(cx + 12f, f + 1.75f, z0 + 3.4f), new Vector3(1.5f, 0.9f, 0.06f), Board);
            m.Box(new Vector3(cx + 12f, f + 3.3f, z0 + 3.0f), new Vector3(3.6f, 0.12f, 1.8f), Yellow);
            // fuel pump: column, dial, hose
            m.Box(new Vector3(cx - 2f, f + 0.85f, z0 + 3.2f), new Vector3(1.1f, 1.7f, 0.7f), Red);
            m.Box(new Vector3(cx - 2f, f + 1.25f, z0 + 3.57f), new Vector3(0.7f, 0.45f, 0.04f), Board);
            m.Octagon(new Vector3(cx - 1.35f, f + 0.8f, z0 + 3.45f), 0.55f, 0.1f, Quaternion.Euler(90f, 0f, 0f), Rubber);
            m.Box(new Vector3(cx - 2f, f + 0.08f, z0 + 3.2f), new Vector3(1.5f, 0.16f, 1.0f), Steel);
            // supplies shelf: uprights, two boards, crates and bottles
            for (int s = -1; s <= 1; s += 2) m.Box(new Vector3(cx + 4f + s * 1.25f, f + 0.9f, z0 + 3.0f), new Vector3(0.1f, 1.8f, 0.6f), Steel);
            for (int k = 0; k < 2; k++)
            {
                float y = 0.55f + k * 0.75f;
                m.Box(new Vector3(cx + 4f, f + y, z0 + 3.0f), new Vector3(2.5f, 0.06f, 0.65f), Wood);
                for (int b = 0; b < 3; b++) m.Box(new Vector3(cx + 3.2f + b * 0.8f, f + y + 0.25f, z0 + 3.0f), new Vector3(0.55f, 0.4f, 0.45f), (b + k) % 2 == 0 ? Crate : Blue);
            }
            // charger: cabinet with a yellow band and a coiled cable
            m.Box(new Vector3(cx + 19f, f + 0.8f, z0 + 3.1f), new Vector3(1.0f, 1.6f, 0.6f), Blue);
            m.Box(new Vector3(cx + 19f, f + 1.35f, z0 + 3.42f), new Vector3(1.02f, 0.14f, 0.04f), Yellow);
            m.Octagon(new Vector3(cx + 19f, f + 0.75f, z0 + 3.45f), 0.5f, 0.1f, Quaternion.Euler(90f, 0f, 0f), Rubber);
            // crew board on the west wall
            m.Box(new Vector3(cx - Width * 0.5f + 0.1f, f + 2.3f, z0 + 12f), new Vector3(0.1f, 1.7f, 3.6f), Board);

            // clutter: tool racks, barrels, crates, cable reels, tyres
            Rack(m, new Vector3(cx + 28.9f, f, z0 + 9f));
            Rack(m, new Vector3(cx + 28.9f, f, z0 + 17f));
            var up = Quaternion.identity; var sideways = Quaternion.Euler(0f, 0f, 90f);
            float[,] barrels = { { 25.8f, 24.4f }, { 26.6f, 24.4f }, { 27.4f, 24.6f }, { 26.1f, 25.3f }, { 27f, 25.5f } };
            for (int i = 0; i < barrels.GetLength(0); i++) m.Octagon(new Vector3(cx + barrels[i, 0], f + 0.45f, z0 + barrels[i, 1]), 0.62f, 0.9f, up, i % 2 == 0 ? Red : Blue);
            m.Box(new Vector3(cx - 27f, f + 0.45f, z0 + 24.4f), new Vector3(1.1f, 0.9f, 1.1f), Crate);
            m.Box(new Vector3(cx - 25.8f, f + 0.45f, z0 + 24.5f), new Vector3(1.1f, 0.9f, 1.1f), Crate);
            m.Box(new Vector3(cx - 26.4f, f + 0.4f, z0 + 25.7f), new Vector3(1.4f, 0.8f, 1.0f), Crate);
            m.Box(new Vector3(cx - 26.5f, f + 1.3f, z0 + 24.5f), new Vector3(1.0f, 0.8f, 1.0f), Crate);
            for (int i = 0; i < 2; i++)
            {
                var c = new Vector3(cx + 24.6f + i * 1.7f, f + 0.6f, z0 + 4f);
                m.Octagon(c + Vector3.left * 0.4f, 1.2f, 0.1f, sideways, Wood);
                m.Octagon(c + Vector3.right * 0.4f, 1.2f, 0.1f, sideways, Wood);
                m.Octagon(c, 0.6f, 0.75f, sideways, i == 0 ? Red : Rubber);
            }
            for (int i = 0; i < 4; i++) m.Octagon(new Vector3(cx - 27f, f + 0.13f + i * 0.26f, z0 + 4.5f), 1.0f, 0.25f, up, Rubber);

            // parked buses: the model when there is one, a block otherwise
            _buses.Clear(); _busOfBay.Clear();
            int count = buses != null ? buses.Count : 0;
            for (int b = 0; b < BayX.Length; b++)
            {
                int index = BusInBay(b, count); var bus = index >= 0 ? buses[index] : null;
                var at = BayBus(b, bus, cx, z0);
                _busOfBay.Add(index);
                _buses.Add(new Bounds(new Vector3(at.x, f + 1.65f, at.z), new Vector3(BusWidth, 3.2f, at.length)));
                var model3d = bus != null ? OwnModel?.Invoke(bus.Type) : null;
                bool own = model3d != null;
                var body = own ? model3d : busPrefab;
                if (body != null)
                {
                    var model = RouteScenery.Spawn(body, new Vector3(at.x, f, at.z), Quaternion.identity, Root);
                    model.name = "ParkedBus" + b;
                    model.transform.localScale = new Vector3(1f, 1f, bus != null && !own ? bus.BodyScaleZ : 1f);
                }
                else
                {
                    m.Box(new Vector3(at.x, f + 1.75f, at.z), new Vector3(BusWidth, 2.9f, at.length), BusPaint);
                    m.Box(new Vector3(at.x, f + 2.3f, at.z), new Vector3(BusWidth + 0.04f, 0.9f, at.length - 1.2f), Glass);
                    for (int w = -1; w <= 1; w += 2) m.Box(new Vector3(at.x, f + 0.5f, at.z + w * (at.length * 0.5f - 2.2f)), new Vector3(BusWidth + 0.1f, 1f, 1f), Rubber);
                }
            }

            DrawGroups = m.Build(Root, material, new MaterialPropertyBlock());

            // words: all through the localisation table
            Sign(new Vector3(cx - 12f, f + 4.2f, z0 + 0.13f), t("depot.hall.desk"), 0.3f, Yellow, 180f);
            Sign(new Vector3(cx, f + 7.0f, z0 + 0.06f), t("depot.title"), 0.45f, Board, 180f);
            RouteText = Sign(new Vector3(cx - 15f, f + 1.9f, z0 + 3.16f), "", 0.075f, Color.white, 180f);
            BusText = Sign(new Vector3(cx - 9f, f + 1.9f, z0 + 3.16f), "", 0.075f, Color.white, 180f);
            DispatchText = Sign(new Vector3(cx + 12f, f + 1.75f, z0 + 3.45f), "", 0.08f, Color.white, 180f);
            FuelText = Sign(new Vector3(cx - 2f, f + 2.1f, z0 + 3.2f), "", 0.075f, Color.white, 180f);
            SuppliesText = Sign(new Vector3(cx + 4f, f + 2.1f, z0 + 3.2f), "", 0.075f, Color.white, 180f);
            ChargerText = Sign(new Vector3(cx + 19f, f + 2.1f, z0 + 3.2f), "", 0.075f, Color.white, 180f);
            CrewText = Sign(new Vector3(cx - Width * 0.5f + 0.17f, f + 2.3f, z0 + 12f), "", 0.16f, Color.white, -90f);
            for (int b = 0; b < BayX.Length; b++)
                Sign(new Vector3(cx + BayX[b], f + DoorHeight + 0.9f, z0 + Depth - 0.05f), string.Format(t("depot.hall.bay"), b + 1), 0.3f, Yellow, 0f);
            _chosenTag = Sign(Vector3.zero, t("depot.chosen"), 0.2f, Yellow, 0f);
            _chosenTag.gameObject.SetActive(false);

            // light: warm points over the bays and the desk, no shadows (the count is capped by MaxLights)
            LightCount = 0;
            foreach (float bx in BayX) Lamp(new Vector3(cx + bx, f + 7.0f, z0 + 19f), 20f, 2.2f);
            Lamp(new Vector3(cx, f + 6.5f, z0 + 5f), 24f, 2.6f);

            // the rain keeps out: a unit box over the inside for the weather's shelter list
            _dry = new GameObject("DryHall").transform; _dry.SetParent(Root, false);
            _dry.position = Bounds.center; _dry.localScale = Bounds.size + new Vector3(1f, 1f, 1f);
        }

        static void Pillar(DepotHallMesh m, Vector3 foot)
        {
            m.Box(foot + new Vector3(0f, Floor + Ceiling * 0.5f, 0f), new Vector3(0.6f, Ceiling, 0.6f), Steel);
            m.Box(foot + new Vector3(0f, Floor + 0.5f, 0f), new Vector3(0.66f, 1.0f, 0.66f), Yellow);
            m.Box(foot + new Vector3(0f, Floor + 0.3f, 0f), new Vector3(0.68f, 0.18f, 0.68f), Rubber);
        }

        static void Rack(DepotHallMesh m, Vector3 at)
        {
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2) m.Box(at + new Vector3(sx * 0.4f, 1.2f, sz * 1.6f), new Vector3(0.08f, 2.4f, 0.08f), Blue);
            for (int s = 0; s < 3; s++)
            {
                float y = 0.4f + s * 0.8f;
                m.Box(at + new Vector3(0f, y, 0f), new Vector3(0.9f, 0.05f, 3.3f), Steel);
                for (int k = 0; k < 3; k++)
                {
                    var colour = (s + k) % 3 == 0 ? Red : (s + k) % 3 == 1 ? Yellow : Crate;
                    m.Box(at + new Vector3(0f, y + 0.17f, -1.0f + k * 1.0f), new Vector3(0.55f, 0.3f, 0.6f), colour);
                }
            }
        }

        void Lamp(Vector3 at, float range, float intensity)
        {
            if (LightCount >= MaxLights) return;
            var light = new GameObject("HallLamp" + LightCount).AddComponent<Light>();
            light.transform.SetParent(Root, false); light.transform.position = at;
            light.type = LightType.Point; light.range = range; light.intensity = intensity; light.shadows = LightShadows.None;
            light.color = new Color(1f, 0.86f, 0.66f);
            LightCount++;
        }

        TextMesh Sign(Vector3 at, string text, float size, Color colour, float yaw)
        {
            var t = new GameObject("Text").AddComponent<TextMesh>(); t.transform.SetParent(Root, false);
            t.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center; t.fontSize = 64; t.characterSize = size; t.fontStyle = FontStyle.Bold; t.color = colour; t.text = text;
            var font = UiFonts.Current; t.font = font; t.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return t;
        }

        /// <summary>Marks the first bay holding the chosen bus.</summary>
        public void ShowChosen(int bus)
        {
            if (_chosenTag == null) return;
            int bay = _busOfBay.IndexOf(bus);
            _chosenTag.gameObject.SetActive(bay >= 0);
            if (bay >= 0) { var b = _buses[bay]; _chosenTag.transform.position = new Vector3(b.center.x, Floor + 4.1f, b.min.z - 0.3f); }
        }

        // ------------------------------------------------------------ inside and outside
        ToyboxWeather _weather; ToyboxClouds _clouds; GameObject _city; Camera _camera;
        bool _sunWas, _cloudsWas, _cityWas; float _farWas; Transform[] _sheltersWas, _sheltersMine;
        readonly List<Renderer> _rainOff = new List<Renderer>();

        /// <summary>
        /// Inside: the sun light is off (it would light the floor through the roof), the clouds, the city and the rain are hidden and
        /// the far plane is short. Outside: exactly what was there before is put back. Local to this screen (host and clients alike);
        /// anything may be null (a test scene without city or weather). Calling it twice with the same value does nothing.
        /// </summary>
        public void SetIndoor(bool inside, ToyboxWeather weather, ToyboxClouds clouds, GameObject city, Camera camera)
        {
            if (inside == Inside) return;
            Inside = inside;
            if (inside)
            {
                _weather = weather; _clouds = clouds; _city = city; _camera = camera;
                if (_weather != null)
                {
                    if (_weather.Sun != null) { _sunWas = _weather.Sun.enabled; _weather.Sun.enabled = false; }
                    _sheltersWas = _weather.Shelters; _sheltersMine = new[] { _dry }; _weather.Shelters = _sheltersMine;
                    _rainOff.Clear();
                    foreach (var r in _weather.GetComponentsInChildren<ParticleSystemRenderer>(true)) if (r.enabled) { r.enabled = false; _rainOff.Add(r); }
                }
                if (_clouds != null) { _cloudsWas = _clouds.gameObject.activeSelf; _clouds.gameObject.SetActive(false); }
                if (_city != null) { _cityWas = _city.activeSelf; _city.SetActive(false); }
                if (_camera != null) { _farWas = _camera.farClipPlane; _camera.farClipPlane = IndoorFarPlane; }
                return;
            }
            if (_weather != null)
            {
                if (_weather.Sun != null) _weather.Sun.enabled = _sunWas;
                if (_weather.Shelters == _sheltersMine) _weather.Shelters = _sheltersWas ?? new Transform[0];   // a new bus may have set its own meanwhile
                foreach (var r in _rainOff) if (r != null) r.enabled = true;
                _rainOff.Clear();
            }
            if (_clouds != null) _clouds.gameObject.SetActive(_cloudsWas);
            if (_city != null) _city.SetActive(_cityWas);
            if (_camera != null && Mathf.Approximately(_camera.farClipPlane, IndoorFarPlane)) _camera.farClipPlane = _farWas;
            _weather = null; _clouds = null; _city = null; _camera = null; _sheltersWas = null; _sheltersMine = null;
        }
    }
}
