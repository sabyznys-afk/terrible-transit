using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Net;
using TerribleTransit.Passengers;

namespace TerribleTransit.Game
{
    /// <summary>One passenger on the replicated Needs Board: only what the board shows, their unmet needs as indices into <see cref="ShiftView.NeedKeys"/>.</summary>
    /// <summary>One of the host's incidents as a client is told of it.</summary>
    public struct IncidentSight
    {
        public TerribleTransit.Passengers.IncidentKind Kind; public int PassengerId; public byte SecondsLeft; public bool Urgent;
    }

    public sealed class BoardRow
    {
        public int Id; public byte Archetype; public PassengerState State; public float Mood;
        public readonly List<KeyValuePair<byte, float>> Unmet = new List<KeyValuePair<byte, float>>();
    }

    /// <summary>
    /// The parts of a shift that do not fit in the 20 Hz scalars (256-byte envelope): the level clock and result, breakdowns, the station plate
    /// readouts, the seat-swap state (status, 5 Hz), and the Needs Board and navigator list (board, 2 Hz). Both are host to client only.
    /// </summary>
    public sealed partial class ShiftView
    {
        public const int StatusLimit = NetExtras.BodyLimit, BoardLimit = NetExtras.BodyLimit, MapRows = 4;

        /// <summary>A status message has arrived on this view (a client; the host fills the fields itself).</summary>
        public bool StatusReceived;
        // ---- station plates and bus
        public int HealthPct = 100, WearPct, NoisePct, MoodPct = 100, DoorWaiting;
        /// <summary>The driver's gearbox (DR-0023): 0 automatic, else the gear + 2 (1 reverse, 2 neutral, 3 first).</summary>
        public byte GearBox;
        public const int GearBoxMax = 10;
        // ---- things the host announces once; a client announces when the count rises
        public int LevelFaults, RecoveryCount, RecoveryFine, PeeveCount; public byte RecoveryStep, RecoveryReason, PeeveArchetype;
        // ---- trouble on board: what is open, and how many were settled so far (a client says so when the count moves)
        public readonly List<IncidentSight> IncidentSights = new List<IncidentSight>();
        public byte IncidentsDone; public TerribleTransit.Passengers.IncidentKind LastDoneKind;
        // ---- seats
        public byte HotSeat, HotSeatLeft; public bool SwapOpen;
        // ---- level (LevelNumber 0: no level or contract on the road)
        public int LevelNumber, Leg, Legs, LevelAngry, MaxAngry, MissedStops, MaxMissedStops, BrokenLeft = -1, ProgressPct, LevelDelivered, LevelFares;
        public byte LevelState, FailReason; public float ElapsedSec, LimitSec; public bool Unlocked, FreeUnlocked;
        /// <summary>The timetable (DR-0028): seconds into the run by which the next stop is due (-1: none), stops reached in time, stops counted.</summary>
        public int DueSec = -1; public byte InTimeStops, TimedStops;

        public byte[] EncodeStatus()
        {
            var w = new ByteWriter();
            w.U8(Broken); w.U8(Pct(HealthPct)); w.U8(Pct(WearPct)); w.U8(Pct(NoisePct)); w.U8(Pct(MoodPct)); w.U8(Byte(DoorWaiting));
            w.U8(GearBox);
            w.U8(Byte(LevelFaults)); w.U8(Byte(RecoveryCount)); w.U8(RecoveryStep); w.U8(RecoveryReason); w.I32(RecoveryFine);
            w.U8(Byte(PeeveCount)); w.U8(PeeveArchetype);
            w.U8(HotSeat); w.U8(HotSeatLeft); w.U8((byte)(SwapOpen ? 1 : 0));
            w.U8(Byte(LevelNumber));
            if (LevelNumber > 0 || Legs > 0)
            {
                w.U8(Byte(Legs)); w.U8(Byte(Leg)); w.U8(LevelState); w.U8(FailReason);
                w.F32(ElapsedSec); w.F32(LimitSec);
                w.I32(LevelAngry); w.I32(MaxAngry); w.I32(MissedStops); w.I32(MaxMissedStops);
                w.I32(BrokenLeft); w.U8(Pct(ProgressPct)); w.I32(LevelDelivered); w.I32(LevelFares);
                w.U8((byte)((Unlocked ? 1 : 0) | (FreeUnlocked ? 2 : 0)));
                w.I32(DueSec); w.U8(InTimeStops); w.U8(TimedStops);
            }
            else w.U8(0);
            int open = System.Math.Min(IncidentSights.Count, TerribleTransit.Passengers.IncidentBoard.MaxOpen);
            w.U8((byte)open);
            for (int i = 0; i < open; i++)
            {
                var it = IncidentSights[i];
                w.U8((byte)it.Kind); w.I32(it.PassengerId); w.U8(it.SecondsLeft); w.U8((byte)(it.Urgent ? 1 : 0));
            }
            w.U8(IncidentsDone); w.U8((byte)LastDoneKind);
            return w.ToArray();
        }

        /// <summary>False (and nothing changes) when the bytes are not a complete, plausible message.</summary>
        public bool DecodeStatus(byte[] data)
        {
            if (data == null || data.Length > StatusLimit) return false;
            var r = new ByteReader(data);
            byte broken = r.U8(); int health = r.U8(), wear = r.U8(), noise = r.U8(), mood = r.U8(), door = r.U8();
            byte gearBox = r.U8(); if (gearBox > GearBoxMax) return false;
            int faults = r.U8(), recoveries = r.U8(); byte step = r.U8(), reason = r.U8(); int fine = r.I32();
            int peeves = r.U8(); byte peeve = r.U8(), hot = r.U8(), hotLeft = r.U8(); int swap = r.U8();
            int level = r.U8(), legs = r.U8();
            int leg = 0, angry = 0, maxAngry = 0, missed = 0, maxMissed = 0, brokenLeft = -1, progress = 0, delivered = 0, fares = 0, flags = 0; byte state = 0, fail = 0; float elapsed = 0f, limit = 0f;
            int due = -1, inTime = 0, timed = 0;
            if (level > 0 || legs > 0)
            {
                leg = r.U8(); state = r.U8(); fail = r.U8(); elapsed = r.F32(); limit = r.F32();
                angry = r.I32(); maxAngry = r.I32(); missed = r.I32(); maxMissed = r.I32();
                brokenLeft = r.I32(); progress = r.U8(); delivered = r.I32(); fares = r.I32(); flags = r.U8();
                due = r.I32(); inTime = r.U8(); timed = r.U8();
                if (due < -1 || inTime > timed) return false;
                if (legs < 1 || leg >= legs || state > (int)Levels.LevelStatus.Failed || fail > (int)Levels.LevelFailReason.Abandoned) return false;
                if (!Finite(elapsed) || !Finite(limit) || elapsed < 0f || limit < 0f || angry < 0 || maxAngry < 0 || missed < 0 || maxMissed < 0 || brokenLeft < -1 || delivered < 0 || fares < 0 || progress > 100 || flags > 3) return false;
            }
            int open = r.U8();
            if (open > TerribleTransit.Passengers.IncidentBoard.MaxOpen) return false;
            var sights = new List<IncidentSight>(open);
            for (int i = 0; i < open; i++)
            {
                int kind = r.U8(), id = r.I32(), left = r.U8(), urgent = r.U8();
                if (kind > (int)TerribleTransit.Passengers.IncidentKind.NeedsHelp || urgent > 1) return false;
                sights.Add(new IncidentSight { Kind = (TerribleTransit.Passengers.IncidentKind)kind, PassengerId = id, SecondsLeft = (byte)left, Urgent = urgent == 1 });
            }
            int done = r.U8(), lastDone = r.U8();
            if (lastDone > (int)TerribleTransit.Passengers.IncidentKind.NeedsHelp) return false;
            if (!r.Ok || !r.AtEnd) return false;
            if (health > 100 || wear > 100 || noise > 100 || mood > 100 || swap > 1 || fine < 0) return false;
            if (hot > (int)Stations.HotSeatState.Cancelled || step > (int)Recovery.RecoveryStep.NightQuiet || reason > (int)Recovery.RecoveryReason.NightPressure || level > Levels.LevelTable.Count) return false;
            Broken = broken; HealthPct = health; WearPct = wear; NoisePct = noise; MoodPct = mood; DoorWaiting = door; GearBox = gearBox;
            LevelFaults = faults; RecoveryCount = recoveries; RecoveryStep = step; RecoveryReason = reason; RecoveryFine = fine;
            PeeveCount = peeves; PeeveArchetype = peeve; HotSeat = hot; HotSeatLeft = hotLeft; SwapOpen = swap != 0;
            LevelNumber = level; Legs = legs; Leg = leg; LevelState = state; FailReason = fail; ElapsedSec = elapsed; LimitSec = limit;
            LevelAngry = angry; MaxAngry = maxAngry; MissedStops = missed; MaxMissedStops = maxMissed; BrokenLeft = brokenLeft; ProgressPct = progress;
            LevelDelivered = delivered; LevelFares = fares; Unlocked = (flags & 1) != 0; FreeUnlocked = (flags & 2) != 0;
            DueSec = due; InTimeStops = (byte)inTime; TimedStops = (byte)timed;
            IncidentSights.Clear(); IncidentSights.AddRange(sights);
            IncidentsDone = (byte)done; LastDoneKind = (TerribleTransit.Passengers.IncidentKind)lastDone;
            StatusReceived = true;
            return true;
        }

        /// <summary>Host: a passenger had enough and said so (the client says the same line when the count moves).</summary>
        public void NotePeeve(string archetypeId) { PeeveCount = (PeeveCount + 1) & 255; PeeveArchetype = ArchetypeIndex(archetypeId); }

        static byte Pct(int v) => (byte)(v < 0 ? 0 : v > 100 ? 100 : v);
        static byte Byte(int v) => (byte)(v < 0 ? 0 : v > 255 ? 255 : v);

        // ------------------------------------------------------------ board

        /// <summary>The world keys a need can be about; index 0 is the overall need of a card without conditions, and stands in for any key not listed.</summary>
        public static readonly string[] NeedKeys = { null, "bus.speed", "bus.lurch", "bus.noise", "bus.door_jammed", "bus.ramp_deployed" };

        /// <summary>Passengers of the board, host order: the ones the text board lists first, then the most urgent.</summary>
        public readonly List<BoardRow> Board = new List<BoardRow>();
        public readonly List<KeyValuePair<StationId, float>> CrewTired = new List<KeyValuePair<StationId, float>>();
        public readonly List<int> MapMetres = new List<int>();
        public bool RestReady, MapPastEnd, BoardReceived; public int MapNext;

        /// <summary>The host's board rows as they come from the shift (rows are written until the message is full).</summary>
        public void SetBoard(IReadOnlyList<NeedsBoardRow> rows)
        {
            Board.Clear();
            if (rows == null) return;
            foreach (var row in rows)
            {
                var b = new BoardRow { Id = row.PassengerId, Archetype = ArchetypeIndex(row.ArchetypeId), State = row.State, Mood = row.Mood };
                foreach (var n in row.Needs)
                {
                    if (n.Met || b.Unmet.Count >= NeedKeys.Length) continue;
                    int key = System.Array.IndexOf(NeedKeys, n.WorldKey);
                    b.Unmet.Add(new KeyValuePair<byte, float>((byte)(key < 0 ? 0 : key), n.Satisfaction01));
                }
                Board.Add(b);
            }
        }

        /// <summary>The replicated board as the rows NeedsBoardText and NeedsTriage work on, by passenger id. Only unmet needs are carried.</summary>
        public List<NeedsBoardRow> BoardRows()
        {
            var list = new List<NeedsBoardRow>();
            foreach (var b in Board)
            {
                var row = new NeedsBoardRow { PassengerId = b.Id, ArchetypeId = ArchetypeName(b.Archetype), State = b.State, Mood = b.Mood };
                foreach (var u in b.Unmet)
                {
                    var key = NeedKeys[u.Key];
                    row.Needs.Add(new Need { WorldKey = key, LabelKey = PassengerNeeds.LabelFor(key), Met = false, Satisfaction01 = u.Value });
                }
                list.Add(row);
            }
            list.Sort((a, c) => a.PassengerId.CompareTo(c.PassengerId));
            return list;
        }

        public byte[] EncodeBoard()
        {
            var w = new ByteWriter();
            w.U8((byte)((RestReady ? 1 : 0) | (MapPastEnd ? 2 : 0)));
            int tired = CrewTired.Count < 8 ? CrewTired.Count : 8;
            w.U8((byte)tired);
            for (int i = 0; i < tired; i++) { w.U8((byte)CrewTired[i].Key); w.U8(Unit(CrewTired[i].Value)); }
            w.U8(Byte(MapNext));
            int nodes = MapMetres.Count < MapRows ? MapMetres.Count : MapRows;
            w.U8((byte)nodes);
            for (int i = 0; i < nodes; i++) { int m = MapMetres[i] < 0 ? 0 : MapMetres[i] > 65535 ? 65535 : MapMetres[i]; w.U8((byte)m); w.U8((byte)(m >> 8)); }
            // as many passengers as fit, whole rows only
            int used = 6 + 2 * tired + 2 * nodes, count = 0;
            while (count < Board.Count && count < 255 && used + 6 + 2 * Board[count].Unmet.Count <= BoardLimit) { used += 6 + 2 * Board[count].Unmet.Count; count++; }
            w.U8((byte)count);
            for (int i = 0; i < count; i++)
            {
                var b = Board[i];
                w.U8((byte)b.Id); w.U8((byte)(b.Id >> 8)); w.U8(b.Archetype); w.U8((byte)b.State); w.U8(Unit(b.Mood)); w.U8((byte)b.Unmet.Count);
                foreach (var u in b.Unmet) { w.U8(u.Key); w.U8(Unit(u.Value)); }
            }
            return w.ToArray();
        }

        public bool DecodeBoard(byte[] data)
        {
            if (data == null || data.Length > BoardLimit) return false;
            var r = new ByteReader(data);
            int flags = r.U8(), tiredCount = r.U8();
            if (flags > 3 || tiredCount > 8) return false;
            var tired = new List<KeyValuePair<StationId, float>>(tiredCount);
            for (int i = 0; i < tiredCount; i++)
            {
                int station = r.U8(); float v = r.U8() / 255f;
                if (station > (int)StationId.Supervisor) return false;
                tired.Add(new KeyValuePair<StationId, float>((StationId)station, v));
            }
            int next = r.U8(), nodeCount = r.U8();
            if (nodeCount > MapRows) return false;
            var metres = new List<int>(nodeCount);
            for (int i = 0; i < nodeCount; i++) { int lo = r.U8(), hi = r.U8(); metres.Add(lo | (hi << 8)); }
            int count = r.U8();
            var rows = new List<BoardRow>();
            for (int i = 0; i < count && r.Ok; i++)
            {
                int lo = r.U8(), hi = r.U8(); byte archetype = r.U8(); int state = r.U8(); float mood = r.U8() / 255f; int unmet = r.U8();
                if (state > (int)PassengerState.Alighted || unmet > NeedKeys.Length) return false;
                var b = new BoardRow { Id = lo | (hi << 8), Archetype = archetype, State = (PassengerState)state, Mood = mood };
                for (int k = 0; k < unmet; k++)
                {
                    byte key = r.U8(); float sat = r.U8() / 255f;
                    if (key >= NeedKeys.Length) return false;
                    b.Unmet.Add(new KeyValuePair<byte, float>(key, sat));
                }
                rows.Add(b);
            }
            if (!r.Ok || !r.AtEnd) return false;
            RestReady = (flags & 1) != 0; MapPastEnd = (flags & 2) != 0; MapNext = next;
            CrewTired.Clear(); CrewTired.AddRange(tired); MapMetres.Clear(); MapMetres.AddRange(metres); Board.Clear(); Board.AddRange(rows);
            BoardReceived = true;
            return true;
        }

        static byte Unit(float v) => v > 0f ? (byte)(v >= 1f ? 255 : (int)(v * 255f + 0.5f)) : (byte)0;
    }
}
