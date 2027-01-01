using System.Collections.Generic;
using System.IO;
using TerribleTransit.Passengers;

namespace TerribleTransit.Events
{
    /// <summary>A director event as a client is told of it. Number is EventSpec.Number.</summary>
    public struct EventSight { public byte Number; public int Instance; public bool Active; public ushort SecondsLeft; }

    /// <summary>A director event that is over; listed for a while so that one lost message loses nothing.</summary>
    public struct EventDone { public int Instance; public byte Number; public EventResult Result; }

    /// <summary>The serious incident that is going on.</summary>
    public struct NightSight
    {
        public const byte NotComing = 255;
        public byte Serial, Level, PoliceLeft, AmbulanceLeft;
        public NightKind Kind; public NightScenario Scenario; public NightFlags Flags;
        public int PassengerId; public bool Talking, Guarded;

        public static NightSight Of(NightIncident i, byte serial) => new NightSight
        {
            Serial = serial, Kind = i.Kind, Scenario = i.Scenario, Flags = i.Flags, PassengerId = i.PassengerId,
            Level = (byte)(i.Level <= 0f ? 0 : i.Level >= 1f ? 255 : (int)(i.Level * 255f)),
            PoliceLeft = Seconds(i.PoliceLeft), AmbulanceLeft = Seconds(i.AmbulanceLeft), Talking = i.TalkLeft > 0f, Guarded = i.GuardLeft > 0f
        };

        static byte Seconds(float s) => s < 0f ? NotComing : (byte)(s >= 254f ? 254 : (int)System.Math.Ceiling(s));
    }

    /// <summary>A finished serious incident: a line of the shift's report.</summary>
    public struct NightReport
    {
        public NightKind Kind; public NightScenario Scenario; public NightEnding Ending; public NightOutcome Outcome;
        public ushort Money; public sbyte Reputation;
    }

    /// <summary>
    /// DR-0034: what the host tells clients about director events and serious incidents (host tag 10). The whole state every time,
    /// so a late joiner and a lost message need nothing else.
    /// </summary>
    public sealed class NightWire
    {
        public const int MaxEvents = 4, MaxDone = 6, MaxReports = 3;
        public readonly List<EventSight> Events = new List<EventSight>();
        public readonly List<EventDone> Done = new List<EventDone>();
        public readonly List<NightReport> Reports = new List<NightReport>();
        public bool HasNight;
        public NightSight Night;

        public bool IsEmpty => Events.Count == 0 && Done.Count == 0 && Reports.Count == 0 && !HasNight;

        public void Clear() { Events.Clear(); Done.Clear(); Reports.Clear(); HasNight = false; Night = default; }

        public byte[] Encode()
        {
            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream))
            {
                int events = System.Math.Min(Events.Count, MaxEvents);
                w.Write((byte)events);
                for (int i = 0; i < events; i++) { var e = Events[i]; w.Write(e.Number); w.Write(e.Instance); w.Write(e.Active); w.Write(e.SecondsLeft); }
                int done = System.Math.Min(Done.Count, MaxDone);
                w.Write((byte)done);
                for (int i = Done.Count - done; i < Done.Count; i++) { var d = Done[i]; w.Write(d.Instance); w.Write(d.Number); w.Write((byte)d.Result); }
                w.Write(HasNight);
                if (HasNight)
                {
                    var n = Night;
                    w.Write(n.Serial); w.Write((byte)n.Kind); w.Write((byte)n.Scenario); w.Write((byte)n.Flags); w.Write(n.PassengerId);
                    w.Write(n.Level); w.Write(n.PoliceLeft); w.Write(n.AmbulanceLeft); w.Write(n.Talking); w.Write(n.Guarded);
                }
                int reports = System.Math.Min(Reports.Count, MaxReports);
                w.Write((byte)reports);
                for (int i = 0; i < reports; i++)
                {
                    var r = Reports[i];
                    w.Write((byte)r.Kind); w.Write((byte)r.Scenario); w.Write((byte)r.Ending); w.Write((byte)r.Outcome); w.Write(r.Money); w.Write(r.Reputation);
                }
            }
            return stream.ToArray();
        }

        /// <summary>False for anything this build would not have written; the content is then cleared.</summary>
        public bool Decode(byte[] data)
        {
            Clear();
            if (data == null) return false;
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data, false)))
                {
                    int events = r.ReadByte();
                    if (events > MaxEvents) return false;
                    for (int i = 0; i < events; i++)
                    {
                        var e = new EventSight { Number = r.ReadByte(), Instance = r.ReadInt32(), Active = r.ReadBoolean(), SecondsLeft = r.ReadUInt16() };
                        if (e.Number < 1 || e.Number > EventCatalog.Count) return Refuse();
                        Events.Add(e);
                    }
                    int done = r.ReadByte();
                    if (done > MaxDone) return Refuse();
                    for (int i = 0; i < done; i++)
                    {
                        var d = new EventDone { Instance = r.ReadInt32(), Number = r.ReadByte(), Result = (EventResult)r.ReadByte() };
                        if (d.Number < 1 || d.Number > EventCatalog.Count || (int)d.Result > (int)EventResult.Aborted) return Refuse();
                        Done.Add(d);
                    }
                    HasNight = r.ReadBoolean();
                    if (HasNight)
                    {
                        var n = new NightSight
                        {
                            Serial = r.ReadByte(), Kind = (NightKind)r.ReadByte(), Scenario = (NightScenario)r.ReadByte(), Flags = (NightFlags)r.ReadByte(), PassengerId = r.ReadInt32(),
                            Level = r.ReadByte(), PoliceLeft = r.ReadByte(), AmbulanceLeft = r.ReadByte(), Talking = r.ReadBoolean(), Guarded = r.ReadBoolean()
                        };
                        if (n.Kind > NightKind.Medical || n.Scenario > NightScenario.Refusing) return Refuse();
                        Night = n;
                    }
                    int reports = r.ReadByte();
                    if (reports > MaxReports) return Refuse();
                    for (int i = 0; i < reports; i++)
                    {
                        var p = new NightReport
                        {
                            Kind = (NightKind)r.ReadByte(), Scenario = (NightScenario)r.ReadByte(), Ending = (NightEnding)r.ReadByte(), Outcome = (NightOutcome)r.ReadByte(),
                            Money = r.ReadUInt16(), Reputation = r.ReadSByte()
                        };
                        if (p.Kind > NightKind.Medical || p.Scenario > NightScenario.Refusing || p.Ending > NightEnding.Unfinished) return Refuse();
                        Reports.Add(p);
                    }
                    return r.BaseStream.Position == r.BaseStream.Length || Refuse();
                }
            }
            catch (EndOfStreamException) { return Refuse(); }
        }

        bool Refuse() { Clear(); return false; }
    }
}
