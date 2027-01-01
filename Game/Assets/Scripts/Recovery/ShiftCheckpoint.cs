using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TerribleTransit.Contracts;
using TerribleTransit.Sim;

namespace TerribleTransit.Recovery
{
    public struct CheckpointPassenger
    {
        public int Id; public string Archetype;
        /// <summary>The stop they wait at; -1 when aboard.</summary>
        public int Stop;
        public float Mood; public bool OwesFare;
        /// <summary>An aboard rider's destination stop plus one; 0 when nobody gave them one.</summary>
        public int Bound;
    }

    public struct CheckpointLuggage { public int Id; public float MassKg, HeightM; public bool Strapped; }

    /// <summary>
    /// A08: what a client needs to finish a shift whose host is gone: the line, the clock, the bus's place, the stops served, the
    /// night (DR-0019) and the people. Not in it: running road events, station cooldowns, crew fatigue, open disputes and complaints (they start
    /// again), and the host's company (the shift is booked to whoever resumes it). Encoded in the contracts'
    /// <see cref="SaveEnvelope"/>, so a damaged one is refused whole.
    /// </summary>
    public sealed class ShiftCheckpoint
    {
        public const int FormatVersion = 7, OldestFormatVersion = 6;
        public const int MaxBody = 256;
        public const int MaxStops = 256, MaxPeople = 1000, MaxLuggage = 64, MaxTypes = 128, MaxTrouble = 128;

        /// <summary>The shift's reward id: kept on resume, so one shift is never paid twice.</summary>
        public string ShiftId = "";
        /// <summary>Rises with every checkpoint of a shift.</summary>
        public int Sequence;
        /// <summary>The shift is over: there is nothing to resume.</summary>
        public bool Finished;
        /// <summary>Indices of the depot's bus and line; level 0 is free mode.</summary>
        public int Bus, Route, Level, Leg;
        /// <summary>The bus's crash damage and broken panes, as the game encodes them; empty when there is none to tell (version 7).</summary>
        public byte[] Body = Array.Empty<byte>();
        /// <summary>A generated line (DR-0029): the seed its route was planned from and the route's hash; 0 and empty on other lines.</summary>
        public int RouteSeed;
        public string RouteHash = "";
        /// <summary>The serious night incident of this shift as the game saved it (DR-0034); empty when there was none.</summary>
        public byte[] Trouble = Array.Empty<byte>();
        public float ChaosBonus;
        // the level clock and the legs already driven
        public float ElapsedSec, LegProgress01;
        public int PriorAngry, PriorMissed, EarlierStops, EarlierMissed, EarlierDelivered, EarlierLeftAngry, EarlierMistakes, EarlierFares;
        // the bus
        public float RouteDistanceM, X, Z, YawDegrees;
        // cases in the luggage bay: a count for the legs already driven, and which of this leg's cases
        public int EarlierStowed;
        public readonly List<int> StowedBags = new List<int>();
        // VIPs delivered: this leg, and the legs already driven
        public int VipsDelivered, EarlierVips;
        /// <summary>The passenger worth a tip on the saved leg (DR-0016), or -1.</summary>
        public int VipId = -1;
        // the shift
        public bool[] StopDone = Array.Empty<bool>();
        // a night shift (empty and false by day): calls made, stops served at least once, calls counted on this visit, seconds until a stop opens again
        public bool Night;
        public int Calls;
        public bool[] EverServed = Array.Empty<bool>(), Called = Array.Empty<bool>();
        public float[] ReopenIn = Array.Empty<float>();
        public int Delivered, LeftAngry, Missed, Fares, DisputesLost, Mistakes;
        public float Heat = 60f, Fuel = 100f, Tyres = 100f;
        public bool FuseBlown;
        public readonly float[] Wear = new float[BusDamage.SystemCount];
        public readonly List<CheckpointPassenger> Passengers = new List<CheckpointPassenger>();
        public readonly List<CheckpointLuggage> Luggage = new List<CheckpointLuggage>();
        public readonly List<string> DeliveredTypes = new List<string>();

        public byte[] Encode(long nowUnixMs)
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, Encoding.UTF8))
            {
                w.Write(ShiftId ?? ""); w.Write(Sequence); w.Write(Finished);
                w.Write(Bus); w.Write(Route); w.Write(Level); w.Write(Leg); w.Write(ChaosBonus);
                w.Write(ElapsedSec); w.Write(LegProgress01); w.Write(PriorAngry); w.Write(PriorMissed);
                w.Write(EarlierStops); w.Write(EarlierMissed); w.Write(EarlierDelivered); w.Write(EarlierLeftAngry); w.Write(EarlierMistakes); w.Write(EarlierFares);
                w.Write(RouteDistanceM); w.Write(X); w.Write(Z); w.Write(YawDegrees);
                w.Write(StopDone.Length); foreach (var done in StopDone) w.Write(done);
                w.Write(Delivered); w.Write(LeftAngry); w.Write(Missed); w.Write(Fares); w.Write(DisputesLost); w.Write(Mistakes);
                w.Write(Heat); w.Write(Fuel); w.Write(Tyres); w.Write(FuseBlown);
                foreach (var wear in Wear) w.Write(wear);
                w.Write(Passengers.Count);
                foreach (var p in Passengers) { w.Write(p.Id); w.Write(p.Archetype ?? ""); w.Write(p.Stop); w.Write(p.Mood); w.Write(p.OwesFare); w.Write(p.Bound); }
                w.Write(Luggage.Count);
                foreach (var l in Luggage) { w.Write(l.Id); w.Write(l.MassKg); w.Write(l.HeightM); w.Write(l.Strapped); }
                w.Write(DeliveredTypes.Count);
                foreach (var type in DeliveredTypes) w.Write(type);
                w.Write(EarlierStowed); w.Write(StowedBags.Count);
                foreach (var id in StowedBags) w.Write(id);
                w.Write(VipsDelivered); w.Write(EarlierVips); w.Write(VipId);
                w.Write(Night);
                if (Night)
                {
                    w.Write(Calls);
                    for (int i = 0; i < StopDone.Length; i++) { w.Write(EverServed[i]); w.Write(Called[i]); w.Write(ReopenIn[i]); }
                }
                w.Write(RouteSeed); w.Write(RouteHash ?? "");
                w.Write(Trouble.Length); w.Write(Trouble);
                w.Write(Body.Length); w.Write(Body);
            }
            return SaveEnvelope.Encode(FormatVersion, Sequence, nowUnixMs, stream.ToArray());
        }

        public static bool TryDecode(byte[] bytes, out ShiftCheckpoint checkpoint)
        {
            checkpoint = null;
            var envelope = SaveEnvelope.Decode(bytes);
            if (!envelope.IsOk) return false;
            int version = (int)envelope.Value.header.FormatVersion;
            if (version < OldestFormatVersion || version > FormatVersion) return false;
            try
            {
                using (var r = new BinaryReader(new MemoryStream(envelope.Value.payload), Encoding.UTF8))
                {
                    var c = new ShiftCheckpoint
                    {
                        ShiftId = r.ReadString(), Sequence = r.ReadInt32(), Finished = r.ReadBoolean(),
                        Bus = r.ReadInt32(), Route = r.ReadInt32(), Level = r.ReadInt32(), Leg = r.ReadInt32(), ChaosBonus = r.ReadSingle(),
                        ElapsedSec = r.ReadSingle(), LegProgress01 = r.ReadSingle(), PriorAngry = r.ReadInt32(), PriorMissed = r.ReadInt32(),
                        EarlierStops = r.ReadInt32(), EarlierMissed = r.ReadInt32(), EarlierDelivered = r.ReadInt32(), EarlierLeftAngry = r.ReadInt32(),
                        EarlierMistakes = r.ReadInt32(), EarlierFares = r.ReadInt32(),
                        RouteDistanceM = r.ReadSingle(), X = r.ReadSingle(), Z = r.ReadSingle(), YawDegrees = r.ReadSingle()
                    };
                    c.StopDone = new bool[Count(r, MaxStops)];
                    for (int i = 0; i < c.StopDone.Length; i++) c.StopDone[i] = r.ReadBoolean();
                    c.Delivered = r.ReadInt32(); c.LeftAngry = r.ReadInt32(); c.Missed = r.ReadInt32(); c.Fares = r.ReadInt32();
                    c.DisputesLost = r.ReadInt32(); c.Mistakes = r.ReadInt32();
                    c.Heat = r.ReadSingle(); c.Fuel = r.ReadSingle(); c.Tyres = r.ReadSingle(); c.FuseBlown = r.ReadBoolean();
                    for (int i = 0; i < c.Wear.Length; i++) c.Wear[i] = r.ReadSingle();
                    for (int i = Count(r, MaxPeople); i > 0; i--)
                        c.Passengers.Add(new CheckpointPassenger { Id = r.ReadInt32(), Archetype = r.ReadString(), Stop = r.ReadInt32(), Mood = r.ReadSingle(), OwesFare = r.ReadBoolean(), Bound = r.ReadInt32() });
                    for (int i = Count(r, MaxLuggage); i > 0; i--)
                        c.Luggage.Add(new CheckpointLuggage { Id = r.ReadInt32(), MassKg = r.ReadSingle(), HeightM = r.ReadSingle(), Strapped = r.ReadBoolean() });
                    for (int i = Count(r, MaxTypes); i > 0; i--) c.DeliveredTypes.Add(r.ReadString());
                    c.EarlierStowed = r.ReadInt32();
                    for (int i = Count(r, MaxLuggage); i > 0; i--) c.StowedBags.Add(r.ReadInt32());
                    c.VipsDelivered = r.ReadInt32(); c.EarlierVips = r.ReadInt32(); c.VipId = r.ReadInt32();
                    c.Night = r.ReadBoolean();
                    if (c.Night)
                    {
                        int stops = c.StopDone.Length;
                        c.Calls = r.ReadInt32();
                        c.EverServed = new bool[stops]; c.Called = new bool[stops]; c.ReopenIn = new float[stops];
                        for (int i = 0; i < stops; i++)
                        {
                            c.EverServed[i] = r.ReadBoolean(); c.Called[i] = r.ReadBoolean(); c.ReopenIn[i] = r.ReadSingle();
                            if (float.IsNaN(c.ReopenIn[i]) || float.IsInfinity(c.ReopenIn[i])) return false;      // that stop would never open
                        }
                        if (c.Calls < 0) return false;
                    }
                    c.RouteSeed = r.ReadInt32(); c.RouteHash = r.ReadString();
                    int trouble = Count(r, MaxTrouble); c.Trouble = r.ReadBytes(trouble);
                    if (c.Trouble.Length != trouble) return false;
                    if (version >= 7)
                    {
                        int body = Count(r, MaxBody); c.Body = r.ReadBytes(body);
                        if (c.Body.Length != body) return false;
                    }
                    if (r.BaseStream.Position != r.BaseStream.Length) return false;
                    checkpoint = c;
                    return true;
                }
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is ArgumentException) { return false; }
        }

        static int Count(BinaryReader r, int max)
        {
            int n = r.ReadInt32();
            if (n < 0 || n > max) throw new FormatException("count");
            return n;
        }
    }
}
