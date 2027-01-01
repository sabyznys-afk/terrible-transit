using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Fleet;
using TerribleTransit.Sim;

namespace TerribleTransit.Game
{
    /// <summary>A bus the crew can take out of the depot. Every bus has its own body and eight-station layout.</summary>
    public sealed class DepotBus
    {
        public string Id, NameKey, NoteKey;
        public BusType Type;
        /// <summary>No art and no layout of its own yet: it drives with its own handling but looks and seats like the city bus.</summary>
        public bool Placeholder;
        /// <summary>Length of the bus's footprint in the bay, relative to DepotHall.BusLength; a placeholder's model is scaled by it.</summary>
        public float BodyScaleZ = 1f;
        /// <summary>The garage's item (Meta/Garage.cs): what is bought, sold and saved.</summary>
        public string ItemId;
        /// <summary>Set for the later buses: their own handling, tank, wear and lines. Null for the five first ones.</summary>
        public VehicleSpec Fleet;

        /// <summary>
        /// This bus in <see cref="ShiftStartParams.Bus"/>: its shop code. For the five first buses that is their type; a later bus
        /// has no enum value of its own (the contracts are frozen), so its number travels in the same field.
        /// </summary>
        public BusType Wire => TerribleTransit.Meta.Garage.BusById(ItemId) is TerribleTransit.Meta.ShopItem item ? (BusType)item.Code : Type;
        public HandlingProfile Handling => Fleet != null ? Fleet.Handling : HandlingProfiles.For(Type);
    }

    /// <summary>
    /// A line of the city. The generated city has exactly one road line (the route the city is drawn around), so every line is that
    /// road, driven from the same start: a range of its 150 m chunks, serving all of its stops or every second one.
    /// </summary>
    public sealed class DepotRoute
    {
        public string Id, NameKey, NoteKey;
        public int FirstChunk, ChunkCount;
        /// <summary>1 serves every stop of the range, 2 every second one (an express); passed stops stay as street furniture.</summary>
        public int StopEvery = 1;
        public int Stops;
        public float LengthM;
        /// <summary>Which road the line runs on: 0 is the downtown road, the others are the extra route folders.</summary>
        public int Road;
        /// <summary>A line generated from the city's road graph (DR-0029): the id of its scenario, else null. Its road is 0, the
        /// city it is planned over; it has no chunks of its own, and its length is a round figure (every shift's route differs).</summary>
        public string Scenario;
        /// <summary>The localisation key of the "stops and metres" line.</summary>
        public string InfoKey => Scenario == null ? "depot.route.info" : "depot.route.generated.info";

        /// <summary>The stops this line serves in a chunk, given the stops that chunk has and how many the line has passed so far.</summary>
        public float[] Serve(float[] stops, ref int passed)
        {
            var kept = new List<float>();
            foreach (var t in stops) { if (passed % Math.Max(1, StopEvery) == 0) kept.Add(t); passed++; }
            return kept.ToArray();
        }
    }

    /// <summary>What the depot offers. Routes are measured from the baked chunks, so the numbers shown are the numbers driven.</summary>
    public static class DepotCatalog
    {
        public const float ChunkMeters = 150f;

        public static IReadOnlyList<DepotBus> Buses { get; } = new[]
        {
            new DepotBus { Id = "city", ItemId = "bus.city", NameKey = "depot.bus.city", NoteKey = "depot.bus.city.note", Type = BusType.CityBus },
            new DepotBus { Id = "mini", ItemId = "bus.minibus", NameKey = "depot.bus.mini", NoteKey = "depot.bus.mini.note", Type = BusType.Minibus, BodyScaleZ = 8.2f / 12.4f },
            new DepotBus { Id = "party", ItemId = "bus.party", NameKey = "depot.bus.party", NoteKey = "depot.bus.party.note", Type = BusType.PartyBus, BodyScaleZ = 11.5f / 12.4f },
            // appended: a bus's index goes over the wire and must not move
            new DepotBus { Id = "regional", ItemId = "bus.regional", NameKey = "depot.bus.regional", NoteKey = "depot.bus.regional.note", Type = BusType.RegionalCoach, BodyScaleZ = 11f / 12.4f },
            new DepotBus { Id = "highway", ItemId = "bus.highway", NameKey = "depot.bus.highway", NoteKey = "depot.bus.highway.note", Type = BusType.HighwayCoach, BodyScaleZ = 13f / 12.4f },
        };

        /// <summary>
        /// The later buses (Documentation/Production/phase2/FLEET.md). They have no art yet: they drive with their own handling,
        /// tank and wear but look and seat like the city bus.
        /// </summary>
        public static IReadOnlyList<DepotBus> FleetBuses { get; } = FleetCatalog.All.Select(s => new DepotBus
        {
            Id = s.Id, ItemId = s.ItemId, Fleet = s, NameKey = "depot.bus." + s.Id, NoteKey = "depot.bus." + s.Id + ".note",
            Type = s.BaseType, Placeholder = true, BodyScaleZ = s.LengthM / 12.4f,
        }).ToArray();

        /// <summary>Every bus: <see cref="Buses"/> and then the fleet's. A bus's index here is the one the depot and the checkpoint carry.</summary>
        public static IReadOnlyList<DepotBus> AllBuses { get; } = Buses.Concat(FleetBuses).ToArray();

        /// <summary>The bus a <see cref="ShiftStartParams.Bus"/> names (<see cref="DepotBus.Wire"/>); the city bus when unknown.</summary>
        public static int BusIndexOfWire(BusType wire)
        {
            for (int i = 0; i < AllBuses.Count; i++) if (AllBuses[i].Wire == wire) return i;
            return 0;
        }

        /// <summary>The three lines over a route of <paramref name="stopsPerChunk"/>.Length chunks. Counts and lengths come from the chunks.</summary>
        public static IReadOnlyList<DepotRoute> Routes(IReadOnlyList<int> stopsPerChunk)
        {
            int n = stopsPerChunk?.Count ?? 0;
            if (n == 0) throw new ArgumentException("a route needs chunks", nameof(stopsPerChunk));
            var list = new List<DepotRoute>
            {
                new DepotRoute { Id = "full", NameKey = "depot.route.full", NoteKey = "depot.route.full.note", FirstChunk = 0, ChunkCount = n },
                new DepotRoute { Id = "short", NameKey = "depot.route.short", NoteKey = "depot.route.short.note", FirstChunk = 0, ChunkCount = Math.Max(1, n / 2) },
                new DepotRoute { Id = "express", NameKey = "depot.route.express", NoteKey = "depot.route.express.note", FirstChunk = 0, ChunkCount = n, StopEvery = 2 },
            };
            foreach (var r in list)
            {
                int passed = 0, served = 0;
                for (int c = r.FirstChunk; c < r.FirstChunk + r.ChunkCount && c < n; c++)
                    for (int s = 0; s < stopsPerChunk[c]; s++) { if (passed % r.StopEvery == 0) served++; passed++; }
                r.Stops = served; r.LengthM = r.ChunkCount * ChunkMeters;
            }
            return list;
        }

        /// <summary>The whole of another road as one line, or null for a folder the depot has no name for.</summary>
        public static DepotRoute Extra(string folder, int road, IReadOnlyList<int> stopsPerChunk, float lengthM)
        {
            string id = IdOf(folder);
            if (id == null || stopsPerChunk == null || stopsPerChunk.Count == 0) return null;
            int stops = 0; foreach (var n in stopsPerChunk) stops += n;
            return new DepotRoute { Id = id, NameKey = "depot.route." + id, NoteKey = "depot.route." + id + ".note", Road = road, ChunkCount = stopsPerChunk.Count, Stops = stops, LengthM = lengthM };
        }

        /// <summary>A line generated over the city's streets; appended after the others, a line's index goes over the wire.</summary>
        public static DepotRoute Generated(string scenario, int stops, float aboutM) =>
            new DepotRoute { Id = scenario, NameKey = "depot.route." + scenario, NoteKey = "depot.route." + scenario + ".note", Scenario = scenario, Stops = stops, LengthM = aboutM };

        /// <summary>The line id of an extra route folder, or null.</summary>
        public static string IdOf(string folder) => folder == "Stage1/RouteB_HillRoad" ? "hill" : folder == "Stage2/RouteC_Harbour" ? "harbour" : folder == "Stage2/RouteD_Ridge" ? "ridge"
            : folder == "Stage3/RouteE_Quarry" ? "quarry" : folder == "Stage4/RouteF_Intercity" ? "intercity" : null;

        public static int BusIndexOf(BusType type)
        {
            for (int i = 0; i < Buses.Count; i++) if (Buses[i].Type == type) return i;
            return 0;
        }
    }

    public enum StartCheck { Ok, NoHost, NotReady, NoChoice, NotPrepared }

    /// <summary>What has to be done to the bus before it leaves the depot (DR-0025). Fuel is no longer one of the hall's jobs
    /// (DR-0033: it is bought at the pump beside the bus); its value stays so that the numbers on the wire do not move.</summary>
    [Flags] public enum DepotTask : byte { None = 0, Fuel = 1, Supplies = 2, Battery = 4, All = 7 }

    /// <summary>
    /// What the crew has decided in the depot, as one model: the bus and the route (set by the host only), who is here and whether
    /// each has said they are ready. Pure C#. The host owns it; clients hold a copy that <see cref="Decode"/> replaces.
    /// </summary>
    public sealed class DepotState
    {
        public const int MaxPlayers = 8;
        public const byte Tag = 0xD0;
        sealed class Entry { public ulong Id; public bool Ready, Host; }

        readonly List<Entry> _players = new List<Entry>();
        public IReadOnlyList<DepotBus> Buses { get; }
        public IReadOnlyList<DepotRoute> Routes { get; }
        public int Bus { get; private set; }
        /// <summary>A played depot: the dispatcher waits until the three jobs are done.</summary>
        public bool NeedsPreparation;
        /// <summary>The jobs the departure waits for.</summary>
        public const DepotTask Required = DepotTask.Supplies | DepotTask.Battery;
        public DepotTask Prepared { get; private set; }
        public int Route { get; private set; }
        /// <summary>Counts every change, so a sender knows when to publish.</summary>
        public int Version { get; private set; }
        public event Action Changed;

        public DepotState(IReadOnlyList<DepotBus> buses, IReadOnlyList<DepotRoute> routes)
        {
            if (buses == null || buses.Count == 0 || routes == null || routes.Count == 0) throw new ArgumentException("the depot needs a bus and a route");
            Buses = buses; Routes = routes;
        }

        public DepotBus SelectedBus => Buses[Bus];
        public DepotRoute SelectedRoute => Routes[Route];
        public int Count => _players.Count;
        public ulong Host { get { foreach (var p in _players) if (p.Host) return p.Id; return 0; } }
        public bool IsHost(ulong player) { foreach (var p in _players) if (p.Id == player) return p.Host; return false; }
        public bool Has(ulong player) => Find(player) != null;
        public bool IsReady(ulong player) { var p = Find(player); return p != null && (p.Ready || p.Host); }
        public IEnumerable<ulong> Players { get { foreach (var p in _players) yield return p.Id; } }

        Entry Find(ulong id) { foreach (var p in _players) if (p.Id == id) return p; return null; }
        void Touch() { Version++; Changed?.Invoke(); }

        public bool Add(ulong player, bool host)
        {
            if (player == 0 || Find(player) != null || _players.Count >= MaxPlayers) return false;
            if (host) foreach (var p in _players) p.Host = false;       // one host at a time
            _players.Add(new Entry { Id = player, Host = host }); Touch(); return true;
        }

        public bool Remove(ulong player)
        {
            var p = Find(player); if (p == null) return false;
            _players.Remove(p); Touch(); return true;
        }

        /// <summary>A player says whether they are ready. The host is ready by starting, so their flag never blocks.</summary>
        public bool SetReady(ulong player, bool ready)
        {
            var p = Find(player); if (p == null || p.Ready == ready) return false;
            p.Ready = ready; Touch(); return true;
        }

        /// <summary>Only the host chooses. Returns false (and changes nothing) for anybody else or an index that does not exist.</summary>
        public bool SelectBus(ulong by, int index)
        {
            if (!IsHost(by) || index < 0 || index >= Buses.Count) return false;
            if (index == Bus) return true;
            Bus = index; Prepared = DepotTask.None; ResetReady(); Touch(); return true;
        }

        public bool SelectRoute(ulong by, int index)
        {
            if (!IsHost(by) || index < 0 || index >= Routes.Count) return false;
            if (index == Route) return true;
            Route = index; ResetReady(); Touch(); return true;
        }

        /// <summary>One job on the bus is finished, by anybody who is in the depot.</summary>
        public bool Prepare(ulong by, DepotTask task)
        {
            if (Find(by) == null || task != DepotTask.Fuel && task != DepotTask.Supplies && task != DepotTask.Battery) return false;
            if ((Prepared & task) == 0) { Prepared |= task; Touch(); }
            return true;
        }

        // a changed choice has to be seen again before anybody is ready for it
        void ResetReady() { foreach (var p in _players) p.Ready = false; }

        public int ReadyCount { get { int n = 0; foreach (var p in _players) if (p.Host || p.Ready) n++; return n; } }

        public StartCheck Check
        {
            get
            {
                if (Host == 0) return StartCheck.NoHost;
                if (NeedsPreparation && (Prepared & Required) != Required) return StartCheck.NotPrepared;
                foreach (var p in _players) if (!p.Host && !p.Ready) return StartCheck.NotReady;
                return StartCheck.Ok;
            }
        }

        public bool CanStart => Check == StartCheck.Ok;

        /// <summary>What goes to the shift (and over the wire in StartShift): the bus type and the route index.</summary>
        public ShiftStartParams ToShift(int seed = 1) => new ShiftStartParams { ShiftSeed = seed, Bus = SelectedBus.Wire, RouteIndex = Route };

        // ------------------------------------------------------------ wire (host to clients, reliable). Never 64 bytes long: the lobby's station table is.
        public byte[] Encode()
        {
            using (var m = new MemoryStream())
            using (var w = new BinaryWriter(m))
            {
                w.Write(Tag); w.Write((byte)Bus); w.Write((byte)Route); w.Write((byte)_players.Count);
                foreach (var p in _players) { w.Write(p.Id); w.Write((byte)((p.Ready ? 1 : 0) | (p.Host ? 2 : 0))); }
                w.Write((byte)Prepared);
                w.Flush(); return m.ToArray();
            }
        }

        /// <summary>Replace this copy with what the host sent. A message that does not fit changes nothing.</summary>
        public bool Decode(byte[] data)
        {
            if (data == null || data.Length < 5 || data[0] != Tag) return false;
            int bus = data[1], route = data[2], n = data[3], done = data[data.Length - 1];
            if (bus >= Buses.Count || route >= Routes.Count || n > MaxPlayers || done > (int)DepotTask.All || data.Length != 5 + n * 9) return false;
            var next = new List<Entry>(); var seen = new HashSet<ulong>(); int hosts = 0;
            using (var r = new BinaryReader(new MemoryStream(data, 4, data.Length - 5)))
                for (int i = 0; i < n; i++)
                {
                    ulong id = r.ReadUInt64(); byte f = r.ReadByte();
                    if (id == 0 || !seen.Add(id) || (f & ~3) != 0) return false;
                    if ((f & 2) != 0) hosts++;
                    next.Add(new Entry { Id = id, Ready = (f & 1) != 0, Host = (f & 2) != 0 });
                }
            if (hosts > 1) return false;
            bool same = bus == Bus && route == Route && done == (int)Prepared && next.Count == _players.Count;
            for (int i = 0; same && i < next.Count; i++) same = next[i].Id == _players[i].Id && next[i].Ready == _players[i].Ready && next[i].Host == _players[i].Host;
            if (same) return true;
            Bus = bus; Route = route; Prepared = (DepotTask)done; _players.Clear(); _players.AddRange(next); Touch(); return true;
        }
    }

    /// <summary>Where the people in the depot stand: the small message that carries it (the client sends its own, the host sends everybody's).</summary>
    public struct DepotSight { public ulong Player; public float X, Z, Yaw; public bool Moving; }

    public static class DepotWire
    {
        public const byte Tag = 0xD0;

        public static byte[] EncodeOne(float x, float z, float yaw, bool moving)
        {
            using (var m = new MemoryStream()) using (var w = new BinaryWriter(m)) { w.Write(Tag); w.Write(x); w.Write(z); w.Write(yaw); w.Write(moving); w.Flush(); return m.ToArray(); }
        }

        public static bool DecodeOne(byte[] data, out float x, out float z, out float yaw, out bool moving)
        {
            x = z = yaw = 0f; moving = false;
            if (data == null || data.Length != 14 || data[0] != Tag) return false;
            using (var r = new BinaryReader(new MemoryStream(data, 1, data.Length - 1))) { x = r.ReadSingle(); z = r.ReadSingle(); yaw = r.ReadSingle(); moving = r.ReadBoolean(); }
            return Finite(x) && Finite(z) && Finite(yaw);
        }

        public static byte[] EncodeAll(IReadOnlyList<DepotSight> sights)
        {
            using (var m = new MemoryStream()) using (var w = new BinaryWriter(m))
            {
                w.Write(Tag); w.Write((byte)sights.Count);
                foreach (var s in sights) { w.Write(s.Player); w.Write(s.X); w.Write(s.Z); w.Write(s.Yaw); w.Write(s.Moving); }
                w.Flush(); return m.ToArray();
            }
        }

        public static bool DecodeAll(byte[] data, List<DepotSight> into)
        {
            if (data == null || data.Length < 2 || data[0] != Tag) return false;
            int n = data[1];
            if (n > DepotState.MaxPlayers || data.Length != 2 + n * 21) return false;
            var read = new List<DepotSight>();
            using (var r = new BinaryReader(new MemoryStream(data, 2, data.Length - 2)))
                for (int i = 0; i < n; i++)
                {
                    var s = new DepotSight { Player = r.ReadUInt64(), X = r.ReadSingle(), Z = r.ReadSingle(), Yaw = r.ReadSingle(), Moving = r.ReadBoolean() };
                    if (s.Player == 0 || !Finite(s.X) || !Finite(s.Z) || !Finite(s.Yaw)) return false;
                    read.Add(s);
                }
            into.Clear(); into.AddRange(read); return true;
        }

        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
    }
}
