using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.Game
{
    /// <summary>Data of Assets/Layout/city_bus_layout.json. Bus-local metres: x right (doors), y up, z forward.</summary>
    [Serializable]
    public sealed class BusLayout
    {
        [Serializable] public sealed class Solid { public string id, kind; public float x, y, z, w, h, l; }
        [Serializable] public sealed class Station { public string id; public float x, y, z, height, eye, cx, cy, cz; public StationId Id => (StationId)Enum.Parse(typeof(StationId), id); public Vector3 Stand => new Vector3(x, y, z); public Vector3 Control => new Vector3(cx, cy, cz); }
        [Serializable] public sealed class Door { public string id; public float z, width; }
        [Serializable] public sealed class Spot { public float x, z; }
        [Serializable] public sealed class Hatch { public float x, z, size; }
        [Serializable] public sealed class Walk { public float x0, x1, z0, z1, rail; }
        [Serializable] public sealed class Work { public float x, z, cx, cy, cz; }

        public float halfWidth, halfLength, floorY, ceilingY, roofY, crewRadius, zoneRadius, maxReach, passengerRadius, seatWidth, seatLength, seatHeight, doorHeight;
        public Door[] doors; public Hatch hatch; public Walk roofWalk; public Work roofWork;
        public Solid[] solids, roofSolids; public Station[] stations; public Spot[] seats, standing;

        public static BusLayout Parse(string json) => JsonUtility.FromJson<BusLayout>(json);
        public Station Of(StationId id) { foreach (var s in stations) if (s.Id == id) return s; throw new ArgumentException(id.ToString()); }
    }

    /// <summary>
    /// Greybox of the eight-station interior, built from the layout data with real colliders and the existing station components.
    /// It is a design prototype: the playable demo still uses the 12 m WN01 bus.
    /// </summary>
    public sealed class BusGreybox : MonoBehaviour
    {
        public TextAsset Layout;
        public GameObject PassengerPrefab;

        public BusLayout Data { get; private set; }
        public StationRegistry Registry { get; private set; }
        public readonly Dictionary<StationId, StationBase> Stations = new Dictionary<StationId, StationBase>();
        public readonly Dictionary<StationId, CapsuleCollider> Crew = new Dictionary<StationId, CapsuleCollider>();
        /// <summary>Parts a cutaway picture switches off.</summary>
        public readonly List<Renderer> RoofShell = new List<Renderer>(), RoofEquipment = new List<Renderer>(), KerbWall = new List<Renderer>();
        public int PassengersShown { get; private set; }

        readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();
        static readonly Color Floor = new Color(0.25f, 0.26f, 0.29f), Wall = new Color(0.80f, 0.80f, 0.77f), Console = new Color(0.80f, 0.50f, 0.18f),
            Metal = new Color(0.55f, 0.55f, 0.58f), Seat = new Color(0.20f, 0.42f, 0.70f), Rail = new Color(0.96f, 0.74f, 0.05f), Ladder = new Color(0.55f, 0.20f, 0.80f);
        static readonly Color[] CrewColours =
        {
            new Color(0.90f, 0.20f, 0.20f), new Color(0.95f, 0.55f, 0.10f), new Color(0.95f, 0.85f, 0.15f), new Color(0.25f, 0.70f, 0.30f),
            new Color(0.10f, 0.70f, 0.70f), new Color(0.55f, 0.30f, 0.80f), new Color(0.90f, 0.35f, 0.65f), new Color(0.95f, 0.95f, 0.95f),
        };

        void Awake()
        {
            Data = BusLayout.Parse(Layout.text); Registry = new StationRegistry();
            Shell();
            foreach (var s in Data.solids) Add(s.id, new Vector3(s.x, s.y, s.z), new Vector3(s.w, s.h, s.l), s.kind == "console" ? Console : s.kind == "ladder" ? Ladder : Metal);
            foreach (var s in Data.roofSolids) RoofEquipment.Add(Add(s.id, new Vector3(s.x, s.y, s.z), new Vector3(s.w, s.h, s.l), s.kind == "rail" ? Rail : Metal));
            for (int i = 0; i < Data.seats.Length; i++)
            {
                var p = Data.seats[i];
                Add("seat_" + (i + 1), new Vector3(p.x, Data.floorY + 0.23f, p.z), new Vector3(Data.seatWidth, 0.46f, Data.seatLength), Seat);
                Add("seatback_" + (i + 1), new Vector3(p.x, Data.floorY + (0.46f + Data.seatHeight) / 2f, p.z - Data.seatLength / 2f + 0.05f), new Vector3(Data.seatWidth, Data.seatHeight - 0.46f, 0.10f), Seat);
            }
            foreach (var s in Data.stations) AddStation(s);
            if (PassengerPrefab != null) AddPassengers();
        }

        /// <summary>Host-side rule for the greybox: a station is claimed only from inside its own zone.</summary>
        public Result TryInteract(StationId id, PlayerId player, Vector3 localPosition)
        {
            var s = Data.Of(id);
            var flat = new Vector2(localPosition.x - s.x, localPosition.z - s.z);
            return flat.magnitude <= Data.zoneRadius ? Stations[id].Interact(player) : Result.Fail(ErrorCode.Denied, "out of range");
        }

        void AddStation(BusLayout.Station s)
        {
            var go = new GameObject("Station_" + s.id); go.transform.SetParent(transform, false); go.transform.localPosition = s.Stand;
            StationBase station;
            switch (s.Id)
            {
                case StationId.Driver: station = go.AddComponent<DriverStation>(); break;
                case StationId.Navigator: station = go.AddComponent<NavigatorStation>(); break;
                case StationId.Conductor: station = go.AddComponent<ConductorStation>(); break;
                case StationId.DoorOperator: station = go.AddComponent<DoorOperatorStation>(); break;
                case StationId.Mechanic: station = go.AddComponent<MechanicStation>(); break;
                case StationId.RoofOperator: station = go.AddComponent<RoofOperatorStation>(); break;
                case StationId.Entertainer: station = go.AddComponent<EntertainerStation>(); break;
                default: station = go.AddComponent<SupervisorStation>(); break;
            }
            station.Init(Registry); Stations[s.Id] = station;

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); body.name = "Crew_" + s.id; body.transform.SetParent(transform, false);
            body.transform.localPosition = s.Stand + Vector3.up * (s.height / 2f);
            body.transform.localScale = new Vector3(2f * Data.crewRadius, s.height / 2f, 2f * Data.crewRadius);
            body.GetComponent<Renderer>().sharedMaterial = Paint(CrewColours[(int)s.Id % CrewColours.Length]);
            Crew[s.Id] = body.GetComponent<CapsuleCollider>();

            var control = GameObject.CreatePrimitive(PrimitiveType.Sphere); control.name = "Control_" + s.id; var marker = control.GetComponent<Collider>(); marker.enabled = false; Destroy(marker);
            control.transform.SetParent(transform, false); control.transform.localPosition = s.Control; control.transform.localScale = Vector3.one * 0.12f;
            control.GetComponent<Renderer>().sharedMaterial = Paint(CrewColours[(int)s.Id % CrewColours.Length]);
        }

        void AddPassengers()
        {
            foreach (var p in Data.seats) Passenger(new Vector3(p.x, Data.floorY - 0.30f, p.z));   // no sitting pose yet: sunk into the seat
            foreach (var p in Data.standing) Passenger(new Vector3(p.x, Data.floorY, p.z));
        }

        void Passenger(Vector3 local)
        {
            var f = new DemoFigure(PassengerPrefab, PassengersShown++, transform);
            f.Root.localPosition = local; f.Root.localRotation = Quaternion.identity; f.SetAngry(false);
        }

        // Floor, walls with the two door openings and the windscreen, and a roof with the hatch cut out of it.
        void Shell()
        {
            var d = Data; float hw = d.halfWidth, hl = d.halfLength, t = 0.08f;
            Add("floor", new Vector3(0f, d.floorY - 0.05f, 0f), new Vector3(2f * hw, 0.10f, 2f * hl), Floor);
            Span("wall_left", -hw - t, -hw, d.floorY, d.ceilingY, -hl, hl, Wall);
            float from = -hl;
            var doors = (BusLayout.Door[])d.doors.Clone(); Array.Sort(doors, (a, b) => a.z.CompareTo(b.z));
            foreach (var door in doors)
            {
                float a = door.z - door.width / 2f, b = door.z + door.width / 2f;
                KerbWall.Add(Span("wall_right", hw, hw + t, d.floorY, d.ceilingY, from, a, Wall));
                KerbWall.Add(Span("header_" + door.id, hw, hw + t, d.floorY + d.doorHeight, d.ceilingY, a, b, Wall));
                from = b;
            }
            KerbWall.Add(Span("wall_right", hw, hw + t, d.floorY, d.ceilingY, from, hl, Wall));
            Span("wall_rear", -hw, hw, d.floorY, d.ceilingY, -hl - t, -hl, Wall);
            Span("wall_front_low", -hw, hw, d.floorY, 1.08f, hl, hl + t, Wall);
            Span("wall_front_header", -hw, hw, 2.45f, d.ceilingY, hl, hl + t, Wall);

            var h = d.hatch; float x0 = h.x - h.size / 2f, x1 = h.x + h.size / 2f, z0 = h.z - h.size / 2f, z1 = h.z + h.size / 2f;
            RoofShell.Add(Span("roof_back", -hw, hw, d.ceilingY, d.roofY, -hl, z0, Wall));
            RoofShell.Add(Span("roof_front", -hw, hw, d.ceilingY, d.roofY, z1, hl, Wall));
            RoofShell.Add(Span("roof_left", -hw, x0, d.ceilingY, d.roofY, z0, z1, Wall));
            RoofShell.Add(Span("roof_right", x1, hw, d.ceilingY, d.roofY, z0, z1, Wall));

            var w = d.roofWalk; float top = d.roofY + w.rail;
            RoofEquipment.Add(Span("guard_left", w.x0 - 0.04f, w.x0, top - 0.04f, top, w.z0, w.z1, Rail));
            RoofEquipment.Add(Span("guard_right", w.x1, w.x1 + 0.04f, top - 0.04f, top, w.z0, w.z1, Rail));
            RoofEquipment.Add(Span("guard_back", w.x0, w.x1, top - 0.04f, top, w.z0 - 0.04f, w.z0, Rail));
            foreach (var z in new[] { w.z0, (w.z0 + w.z1) / 2f, w.z1 }) foreach (var x in new[] { w.x0 - 0.02f, w.x1 + 0.02f })
                RoofEquipment.Add(Add("guard_post", new Vector3(x, d.roofY + w.rail / 2f, z), new Vector3(0.04f, w.rail, 0.04f), Rail));
        }

        Renderer Span(string name, float x0, float x1, float y0, float y1, float z0, float z1, Color c) =>
            Add(name, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, y1 - y0, z1 - z0), c);

        Renderer Add(string name, Vector3 local, Vector3 size, Color colour)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; g.transform.SetParent(transform, false);
            g.transform.localPosition = local; g.transform.localScale = size;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = Paint(colour); return r;
        }

        Material Paint(Color c)
        {
            if (!_materials.TryGetValue(c, out var m)) _materials[c] = m = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial.shader) { color = c };
            return m;
        }
    }
}
