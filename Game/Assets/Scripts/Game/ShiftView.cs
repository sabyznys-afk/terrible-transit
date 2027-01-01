using System.Collections.Generic;
using TerribleTransit.Net;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>One passenger as a screen needs to know them. Stop is -1 when aboard.</summary>
    public struct PassengerSight
    {
        public int Id, Stop; public byte Archetype; public PassengerState State; public bool HoldsSeat; public float Mood;
        /// <summary>On the floor or getting up, on the host's screen: every client plays the same fall (DR-0036).</summary>
        public bool Down;
    }

    /// <summary>
    /// Everything a screen shows about a running shift. The host fills it from the simulation; a client receives it over the
    /// network. The HUD and the passenger models read only this, so both sides draw the same thing from the same code.
    /// </summary>
    public sealed partial class ShiftView
    {
        public const int ScalarLimit = 256, PassengerLimit = 1000, BytesPerPassenger = 8;

        public Vector3 BusPosition; public Quaternion BusRotation = Quaternion.identity;
        public float BusDistance, SpeedKph, Lurch;
        public DoorState Door; public EntertainerMode Music;
        /// <summary>
        /// A client's new view holds zeros until the host has been heard, its state and its passengers both: whatever watches the
        /// view for changes takes no starting point before that, or everything that already happened would look like news.
        /// </summary>
        public bool AwaitingHost { get => _unheard != 0; set => _unheard = value ? UnheardState | UnheardPassengers : 0; }
        const int UnheardState = 1, UnheardPassengers = 2;
        int _unheard;
        public bool Boarding, Docked, Parked, AtEnd, Finished, Dispute, FuseBlown, Overheating;
        public int Delivered, Fares, Missed, LeftAngry, DisputesLost, FareQueue, RoofItems, Unstrapped, RoofLost, Complaints, Stamps, Upheld, Overruled;
        public float Heat, Fuel, Tyres, ComplaintKph, ComplaintLurch;
        /// <summary>Sound-only counters kept on THIS machine (not encoded, not sent): rising edges make a sound in AudioCues. DemoGame fills them.</summary>
        public int Tumbles, BagThrows;
        /// <summary>B06 failed systems (one bit per BusSystem). Not in the scalars: the status message carries it (DR-0015).</summary>
        public byte Broken;
        /// <summary>Passengers hit by a suitcase so far, and who was hit last (the host decides; a client plays the fall).</summary>
        public int BagKnocks, LastKnockId;
        /// <summary>The passenger worth a tip (DR-0016), or -1: every screen marks them.</summary>
        public int VipId = -1;
        /// <summary>Road events as the screen needs them, REPLICATED: running counts (a client sees a count rise and shows the event) and the kind of the latest warned / landed one (ShiftEventKind).</summary>
        public int RoadWarnings, RoadHits, RoadAvoids; public byte LastWarnKind, LastHitKind;
        /// <summary>Result of a finished shift and where the host's company stands; Stars is 0 while the shift runs.</summary>
        public int Stars, CashEarned, CompanyStage, CompanyShifts, CompanyCash, GoodShifts; public bool Promoted;
        /// <summary>Why the stars came out as they did: whole percent of stops served, passengers kept, care, and the total.</summary>
        public int PartServed, PartKept, PartCare, PartQuality;
        public int NextStop = -1, NextStopWaiting; public float NextStopDistance;
        /// <summary>Which stops are served (closed) right now, by stop number.</summary>
        public bool[] ServedStops = System.Array.Empty<bool>();
        /// <summary>Operator of each station, indexed by StationId; 0 = nobody.</summary>
        public readonly ulong[] Operators = new ulong[8];
        public readonly List<PassengerSight> Passengers = new List<PassengerSight>();
        public readonly List<CrewSight> Crew = new List<CrewSight>();

        public int Aboard { get { int n = 0; foreach (var p in Passengers) if (p.Stop < 0 && p.State != PassengerState.Alighted) n++; return n; } }
        public int Angry { get { int n = 0; foreach (var p in Passengers) if (p.Stop < 0 && p.State == PassengerState.Agitated) n++; return n; } }

        static readonly string[] Archetypes = Sorted();
        static string[] Sorted() { var l = new List<string>(PassengerBehaviours.ArchetypeIds); l.Sort(System.StringComparer.Ordinal); return l.ToArray(); }
        public static string ArchetypeName(byte i) => i < Archetypes.Length ? Archetypes[i] : "carl";
        static byte ArchetypeIndex(string id) { int i = System.Array.IndexOf(Archetypes, id); return (byte)(i < 0 ? 255 : i); }

        /// <summary>Fills the shift part from the simulation (host side). The bus pose and the operators are set by the caller.</summary>
        public void Read(DemoShift shift, float busDistance)
        {
            BusDistance = busDistance;
            Door = shift.Door.State; Music = shift.Entertainer.Mode; Boarding = shift.Boarding;
            Docked = shift.DockedStop >= 0 && shift.Served(shift.DockedStop); Finished = shift.Finished; Dispute = shift.OpenDispute >= 0;
            Delivered = shift.Delivered; Fares = shift.Fares; Missed = shift.Missed; LeftAngry = shift.LeftAngry; DisputesLost = shift.DisputesLost;
            FareQueue = shift.Conductor.Queue.Count; RoofItems = shift.Roof.Items.Count; Unstrapped = shift.Unstrapped; RoofLost = shift.Roof.Lost;
            Complaints = shift.Complaints.Count; Stamps = shift.Supervisor.StampsLeft; Upheld = shift.Supervisor.Upheld; Overruled = shift.Supervisor.Overruled;
            ComplaintKph = Complaints > 0 ? shift.Complaints[0].SpeedKph : 0f; ComplaintLurch = Complaints > 0 ? shift.Complaints[0].Lurch : 0f;
            var m = shift.Mechanic; Heat = m.Heat; Fuel = m.Fuel; Tyres = m.TyreHealth; FuseBlown = m.FuseBlown; Overheating = m.Overheating;
            NextStop = shift.NextStop;
            if (ServedStops.Length != shift.StopCount) ServedStops = new bool[shift.StopCount];
            for (int s = 0; s < ServedStops.Length; s++) ServedStops[s] = shift.Served(s);
            VipId = shift.VipId;
            Broken = shift.BrokenMask;
            NextStopWaiting = NextStop >= 0 ? shift.Waiting(NextStop).Count : 0;
            NextStopDistance = NextStop >= 0 ? shift.StopDistance(NextStop) - busDistance : 0f;
            Passengers.Clear();
            foreach (var a in shift.Sim.Agents) if (a.State != PassengerState.Alighted) Passengers.Add(Sight(a, -1));
            foreach (var a in shift.Pending) Passengers.Add(Sight(a, shift.DockedStop));      // A16: still outside, on the way through the door
            for (int s = 0; s < shift.StopCount; s++)
                foreach (var a in shift.Waiting(s)) Passengers.Add(Sight(a, s));
        }

        static PassengerSight Sight(PassengerAgent a, int stop) =>
            new PassengerSight { Id = a.Id, Stop = stop, Archetype = ArchetypeIndex(a.ArchetypeId), State = a.State, HoldsSeat = a.HoldsSeat, Mood = a.Mood };

        public byte[] EncodeScalars()
        {
            var w = new ByteWriter();
            w.F32(BusPosition.x); w.F32(BusPosition.y); w.F32(BusPosition.z);
            w.F32(BusRotation.x); w.F32(BusRotation.y); w.F32(BusRotation.z); w.F32(BusRotation.w);
            w.F32(BusDistance); w.F32(SpeedKph); w.F32(Lurch);
            w.U8((byte)Door); w.U8((byte)Music);
            int flags = (Boarding ? 1 : 0) | (Docked ? 2 : 0) | (Parked ? 4 : 0) | (AtEnd ? 8 : 0) | (Finished ? 16 : 0) | (Dispute ? 32 : 0) | (FuseBlown ? 64 : 0) | (Overheating ? 128 : 0);
            w.U8((byte)flags);
            foreach (var n in new[] { Delivered, Fares, Missed, LeftAngry, DisputesLost, FareQueue, RoofItems, Unstrapped, RoofLost, Complaints, Stamps, Upheld, Overruled, NextStop, NextStopWaiting }) w.I32(n);
            w.F32(Heat); w.F32(Fuel); w.F32(Tyres); w.F32(ComplaintKph); w.F32(ComplaintLurch); w.F32(NextStopDistance);
            foreach (var o in Operators) w.U64(o);
            w.U8((byte)Stars); w.U8((byte)CompanyStage); w.U8((byte)GoodShifts); w.U8((byte)(Promoted ? 1 : 0));
            w.U8((byte)PartServed); w.U8((byte)PartKept); w.U8((byte)PartCare); w.U8((byte)PartQuality);
            w.I32(CashEarned); w.I32(CompanyShifts); w.I32(CompanyCash);
            w.I32(BagKnocks); w.I32(LastKnockId); w.I32(VipId);
            w.I32(RoadWarnings); w.I32(RoadHits); w.I32(RoadAvoids); w.U8(LastWarnKind); w.U8(LastHitKind);
            // one bit for each stop, so every screen marks the same ones
            w.I32(ServedStops.Length);
            for (int i = 0; i < ServedStops.Length; i += 8)
            {
                int bits = 0; for (int b = 0; b < 8 && i + b < ServedStops.Length; b++) if (ServedStops[i + b]) bits |= 1 << b;
                w.U8((byte)bits);
            }
            return w.ToArray();
        }

        /// <summary>False (and nothing changes) when the bytes are not a complete, finite message.</summary>
        public bool DecodeScalars(byte[] data)
        {
            var r = new ByteReader(data);
            var f = new float[10]; for (int i = 0; i < f.Length; i++) f[i] = r.F32();
            var door = r.U8(); var music = r.U8(); int flags = r.U8();
            var n = new int[15]; for (int i = 0; i < n.Length; i++) n[i] = r.I32();
            var g = new float[6]; for (int i = 0; i < g.Length; i++) g[i] = r.F32();
            var ops = new ulong[8]; for (int i = 0; i < ops.Length; i++) ops[i] = r.U64();
            int stars = r.U8(), stage = r.U8(), good = r.U8(), promoted = r.U8(), pServed = r.U8(), pKept = r.U8(), pCare = r.U8(), pQuality = r.U8(), earned = r.I32(), shifts = r.I32(), cash = r.I32();
            int knocks = r.I32(), knocked = r.I32(), vip = r.I32();
            if (knocks < 0 || vip < -1) return false;
            int roadWarn = r.I32(), roadHit = r.I32(), roadAvoid = r.I32(), warnKind = r.U8(), hitKind = r.U8();
            if (roadWarn < 0 || roadHit < 0 || roadAvoid < 0 || warnKind > (int)ShiftEventKind.FlatTyre || hitKind > (int)ShiftEventKind.FlatTyre) return false;
            int stopCount = r.I32();
            if (stopCount < 0 || stopCount > TerribleTransit.Recovery.ShiftCheckpoint.MaxStops) return false;
            var served = new bool[stopCount];
            for (int i = 0; i < stopCount; i += 8) { int bits = r.U8(); for (int b = 0; b < 8 && i + b < stopCount; b++) served[i + b] = (bits & 1 << b) != 0; }
            if (stars > 5 || stage >= Progression.Stages.Length || good > Progression.Window || pServed > 100 || pKept > 100 || pCare > 100 || pQuality > 100) return false;
            if (!r.Ok || !r.AtEnd || !System.Enum.IsDefined(typeof(DoorState), (int)door) || !System.Enum.IsDefined(typeof(EntertainerMode), (int)music)) return false;
            foreach (var v in f) if (float.IsNaN(v) || float.IsInfinity(v)) return false;
            foreach (var v in g) if (float.IsNaN(v) || float.IsInfinity(v)) return false;
            BusPosition = new Vector3(f[0], f[1], f[2]); BusRotation = new Quaternion(f[3], f[4], f[5], f[6]); BusDistance = f[7]; SpeedKph = f[8]; Lurch = f[9];
            Door = (DoorState)door; Music = (EntertainerMode)music;
            ServedStops = served;
            Boarding = (flags & 1) != 0; Docked = (flags & 2) != 0; Parked = (flags & 4) != 0; AtEnd = (flags & 8) != 0; Finished = (flags & 16) != 0; Dispute = (flags & 32) != 0; FuseBlown = (flags & 64) != 0; Overheating = (flags & 128) != 0;
            Delivered = n[0]; Fares = n[1]; Missed = n[2]; LeftAngry = n[3]; DisputesLost = n[4]; FareQueue = n[5]; RoofItems = n[6]; Unstrapped = n[7]; RoofLost = n[8]; Complaints = n[9]; Stamps = n[10]; Upheld = n[11]; Overruled = n[12]; NextStop = n[13]; NextStopWaiting = n[14];
            Heat = g[0]; Fuel = g[1]; Tyres = g[2]; ComplaintKph = g[3]; ComplaintLurch = g[4]; NextStopDistance = g[5];
            System.Array.Copy(ops, Operators, 8);
            Stars = stars; CompanyStage = stage; GoodShifts = good; Promoted = promoted != 0; PartServed = pServed; PartKept = pKept; PartCare = pCare; PartQuality = pQuality; CashEarned = earned; CompanyShifts = shifts; CompanyCash = cash;
            BagKnocks = knocks; LastKnockId = knocked; VipId = vip; RoadWarnings = roadWarn; RoadHits = roadHit; RoadAvoids = roadAvoid; LastWarnKind = (byte)warnKind; LastHitKind = (byte)hitKind;
            _unheard &= ~UnheardState;
            return true;
        }

        /// <summary>True and the crew member when this player has a body.</summary>
        public bool TryCrew(ulong player, out CrewSight sight)
        {
            foreach (var c in Crew) if (c.Player == player) { sight = c; return true; }
            sight = default; return false;
        }

        public byte[] EncodeCrew()
        {
            var w = new ByteWriter();
            int count = Mathf.Min(Crew.Count, CrewRoster.Size);
            w.U8((byte)count);
            for (int i = 0; i < count; i++)
            {
                var c = Crew[i];
                w.U64(c.Player); w.U8((byte)((int)c.Level | (c.Moving ? 128 : 0))); w.F32(c.X); w.F32(c.Z); w.F32(c.Yaw);
            }
            return w.ToArray();
        }

        public bool DecodeCrew(byte[] data)
        {
            var r = new ByteReader(data);
            int count = r.U8();
            if (count > CrewRoster.Size) return false;
            var list = new List<CrewSight>(count);
            for (int i = 0; i < count && r.Ok; i++)
            {
                ulong player = r.U64(); int level = r.U8(); float x = r.F32(), z = r.F32(), yaw = r.F32();
                if ((level & 127) > 1 || !Finite(x) || !Finite(z) || !Finite(yaw)) return false;
                list.Add(new CrewSight { Player = player, Level = (TerribleTransit.Crew.CrewLevel)(level & 127), Moving = (level & 128) != 0, X = x, Z = z, Yaw = yaw });
            }
            if (!r.Ok || !r.AtEnd) return false;
            Crew.Clear(); Crew.AddRange(list);
            return true;
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        public byte[] EncodePassengers()
        {
            var w = new ByteWriter();
            int count = Mathf.Min(Passengers.Count, (PassengerLimit - 1) / BytesPerPassenger);   // aboard come first, so a cut only loses far-away waiting people
            w.U8((byte)count);
            for (int i = 0; i < count; i++)
            {
                var p = Passengers[i];
                w.U8((byte)p.Id); w.U8((byte)(p.Id >> 8)); w.U8((byte)(p.Id >> 16)); w.U8((byte)(p.Id >> 24));
                w.U8(p.Archetype); w.U8((byte)((int)p.State | (p.HoldsSeat ? 128 : 0) | (p.Down ? 64 : 0))); w.U8((byte)(p.Stop + 1)); w.U8((byte)Mathf.RoundToInt(Mathf.Clamp01(p.Mood) * 255f));
            }
            return w.ToArray();
        }

        public bool DecodePassengers(byte[] data)
        {
            var r = new ByteReader(data);
            int count = r.U8();
            var list = new List<PassengerSight>(count);
            for (int i = 0; i < count && r.Ok; i++)
            {
                int id = r.U8() | (r.U8() << 8) | (r.U8() << 16) | (r.U8() << 24);
                byte archetype = r.U8(); int state = r.U8(); int stop = r.U8() - 1; float mood = r.U8() / 255f;
                if ((state & 63) > (int)PassengerState.Alighted) return false;
                list.Add(new PassengerSight { Id = id, Archetype = archetype, State = (PassengerState)(state & 63), HoldsSeat = (state & 128) != 0, Down = (state & 64) != 0, Stop = stop, Mood = mood });
            }
            if (!r.Ok || !r.AtEnd) return false;
            Passengers.Clear(); Passengers.AddRange(list);
            _unheard &= ~UnheardPassengers;
            return true;
        }
    }
}
