using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TerribleTransit.Sim
{
    /// <summary>The parts of the bus that can be hit. The order is what the company save writes: add only at the end.</summary>
    public enum BusZone
    {
        FrontBumper, FrontPanel, Windscreen, HeadlampLeft, HeadlampRight, MirrorLeft, MirrorRight, SideLeft, SideRight, WindowsLeft, WindowsRight,
        DoorFront, DoorMiddle, RearBumper, RearBody, TailLampLeft, TailLampRight, WheelFrontLeft, WheelFrontRight, WheelRearLeft, WheelRearRight
    }

    /// <summary>
    /// Body damage by zone, 0 (sound) to 100 each, from where and how hard the bus is hit. Pure C#, deterministic.
    /// Wear of the systems stays in <see cref="BusDamage"/>; this is what was struck. All numbers are PROVISIONAL (assumed, not played).
    /// Right is the kerb side, with the doors.
    /// </summary>
    public sealed partial class BusBodyDamage
    {
        public const int ZoneCount = 21;
        public const float Max = 100f, LightAt = 8f, MediumAt = 30f, HeavyAt = 60f;
        /// <summary>A hit slower than this across the surface (metres per second) leaves nothing.</summary>
        public const float HarmlessMps = 1f;
        /// <summary>Points per metre scraped along a surface, and the most scraping alone can do (short of a heavy dent).</summary>
        public const float ScrapePerMetre = 1.6f, ScrapeCap = 45f;
        /// <summary>Sum of all zone points that counts as a whole bus lost, for the health figure.</summary>
        public const float LossAt = 1400f;
        public const float MinPower = 0.5f, MinBrakes = 0.55f, MinGrip = 0.65f, MinDamping = 0.3f;
        public const float NosePullDeg = 0.6f, NoseBrakeLoss = 0.1f;
        /// <summary>Wear of a system per point a hit adds to the zone in front of it.</summary>
        public const float LightStrain = 0.5f, DoorStrain = 0.5f, TyreStrain = 0.5f, BrakeStrain = 0.2f, EngineStrain = 0.4f;

        readonly float[] _points = new float[ZoneCount];

        public float Points(BusZone zone) => _points[(int)zone];
        /// <summary>0 sound, 1 scratched, 2 dented or cracked, 3 broken or hanging.</summary>
        public int Level(BusZone zone) => LevelOf(_points[(int)zone]);
        public static int LevelOf(float points) => points >= HeavyAt ? 3 : points >= MediumAt ? 2 : points >= LightAt ? 1 : 0;
        public bool Any { get { foreach (float p in _points) if (p >= LightAt) return true; return false; } }
        public int DamagedZones { get { int n = 0; foreach (float p in _points) if (p >= LightAt) n++; return n; } }
        /// <summary>Health the body damage takes off, 0 to 1.</summary>
        public float Loss01 { get { float sum = 0f; foreach (float p in _points) sum += p; return Math.Min(1f, sum / LossAt); } }

        /// <summary>
        /// Body damage alone never takes a bus under this health: damage is kept between shifts and costs money to mend, and a level
        /// fails at zero, so a crashed bus must still be able to go out and earn it.
        /// </summary>
        public const float HealthFloor = 0.1f;
        /// <summary>The bus's health, 1 new .. 0 destroyed, from what the wear of its systems leaves and this body damage.</summary>
        public float HealthAfter(float wearHealth) => Math.Max(Math.Min(wearHealth, HealthFloor), wearHealth - Loss01);

        public void Add(BusZone zone, float points)
        {
            if (points > 0f && !float.IsInfinity(points)) _points[(int)zone] = Math.Min(Max, _points[(int)zone] + points);
        }
        public void Set(BusZone zone, float points)
        {
            if (float.IsNaN(points)) return;
            _points[(int)zone] = Math.Max(0f, Math.Min(Max, points));
            if (_points[(int)zone] < LightAt) ClearPanesOf(zone);
        }
        public void CopyFrom(BusBodyDamage other)
        {
            if (other == null) return;
            Array.Copy(other._points, _points, ZoneCount); Array.Copy(other._panes, _panes, _panes.Length); Glazing = other.Glazing;
        }
        public void RepairAll() { Array.Clear(_points, 0, ZoneCount); Array.Clear(_panes, 0, _panes.Length); }

        /// <summary>Points of a hit at this speed across the surface, before the zone's weight: about 18 at 10 km/h, 73 at 30 km/h.</summary>
        public static float HitPoints(float closingMps) => !(closingMps > HarmlessMps) ? 0f : Math.Min(Max, (closingMps - HarmlessMps) * 10f);

        /// <summary>The price of putting one zone right, whole cash.</summary>
        public static int PriceOf(BusZone zone, float points)
        {
            points = (float)Math.Floor(points);                    // whole points, as the save and the wire carry them
            if (points < LightAt) return 0;
            int full;
            switch (zone)
            {
                case BusZone.Windscreen: full = 150; break;
                case BusZone.RearBody: full = 130; break;
                case BusZone.DoorFront: case BusZone.DoorMiddle: full = 110; break;
                case BusZone.HeadlampLeft: case BusZone.HeadlampRight: case BusZone.TailLampLeft: case BusZone.TailLampRight: full = 40; break;
                case BusZone.MirrorLeft: case BusZone.MirrorRight: full = 35; break;
                default: full = 90; break;
            }
            return (int)Math.Round(full * (0.2f + 0.8f * Math.Min(Max, points) / Max));
        }

        /// <summary>The most damaged zone, by whole points; false when the body is sound.</summary>
        public bool TryWorst(out BusZone zone)
        {
            zone = default; int most = 0;
            for (int i = 0; i < ZoneCount; i++)
            {
                int points = (int)Math.Floor(_points[i]);
                if (points >= LightAt && points > most) { most = points; zone = (BusZone)i; }
            }
            return most > 0;
        }

        /// <summary>The price of the whole body.</summary>
        public int Price { get { int n = 0; for (int i = 0; i < ZoneCount; i++) n += PriceOf((BusZone)i, _points[i]); return n; } }

        /// <summary>
        /// How the bus drives with this body damage and these failed systems. Nothing here reaches zero: a wreck is slow and
        /// wayward, never stuck.
        /// </summary>
        public BusHandling Handling(BusDamage systems)
        {
            var h = BusHandling.Sound;
            var engine = Level(BusZone.RearBody);                 // the engine is at the back
            if (engine >= 2) h.Power = engine == 3 ? 0.65f : 0.85f;
            Wheel(BusZone.WheelFrontLeft, -1f, true, ref h); Wheel(BusZone.WheelFrontRight, 1f, true, ref h);
            Wheel(BusZone.WheelRearLeft, 0f, false, ref h); Wheel(BusZone.WheelRearRight, 0f, false, ref h);
            if (Level(BusZone.FrontPanel) == 3)                   // a stove-in nose: bent steering linkage and a pinched air line
            {
                h.SteerPullDeg += FrontSide * NosePullDeg;
                h.Brakes -= NoseBrakeLoss;
            }
            if (systems != null)
            {
                var m = systems.Modifiers;
                h.Power *= m.EnginePowerCap;
                h.Brakes *= m.BrakeFactor;
                h.SteerPullDeg += m.SteeringBias * 12f;           // the flat tyre's share of the wheel, as an angle
            }
            h.Power = Math.Max(MinPower, h.Power); h.Brakes = Math.Max(MinBrakes, h.Brakes);
            h.Grip = Math.Max(MinGrip, h.Grip); h.Damping = Math.Max(MinDamping, h.Damping);
            return h;
        }

        /// <summary>The side of the nose that took more: +1 right, -1 left. Whole points, so that host and client agree.</summary>
        public float FrontSide => Whole(BusZone.HeadlampRight) + Whole(BusZone.MirrorRight) + Whole(BusZone.WheelFrontRight)
            >= Whole(BusZone.HeadlampLeft) + Whole(BusZone.MirrorLeft) + Whole(BusZone.WheelFrontLeft) ? 1f : -1f;
        int Whole(BusZone zone) => (int)Math.Floor(_points[(int)zone]);

        /// <summary>The points of every zone as they are now, for <see cref="StrainSystems"/>.</summary>
        public void CopyPoints(float[] into) => Array.Copy(_points, into, ZoneCount);

        /// <summary>
        /// What a hit does to the systems behind the panels, from how much each zone has grown since <paramref name="before"/>:
        /// lamps wear the lights, doors the door mechanism, wheels the tyres and brakes, the tail the engine.
        /// </summary>
        public void StrainSystems(BusDamage systems, float[] before)
        {
            if (systems == null || before == null || before.Length < ZoneCount) return;
            float Rise(BusZone zone) => Math.Max(0f, _points[(int)zone] - before[(int)zone]);
            float Most(BusZone a, BusZone b) => Math.Max(Rise(a), Rise(b));
            float lamps = Math.Max(Most(BusZone.HeadlampLeft, BusZone.HeadlampRight), Most(BusZone.TailLampLeft, BusZone.TailLampRight));
            float wheels = Math.Max(Most(BusZone.WheelFrontLeft, BusZone.WheelFrontRight), Most(BusZone.WheelRearLeft, BusZone.WheelRearRight));
            systems.Strain(BusSystem.Lights, lamps * LightStrain);
            systems.Strain(BusSystem.Door, Most(BusZone.DoorFront, BusZone.DoorMiddle) * DoorStrain);
            if (wheels > 0f)
                systems.PullTo(Rise(BusZone.WheelFrontLeft) + Rise(BusZone.WheelRearLeft) > Rise(BusZone.WheelFrontRight) + Rise(BusZone.WheelRearRight) ? -1 : 1);
            systems.Strain(BusSystem.Tyres, wheels * TyreStrain);
            systems.Strain(BusSystem.Brakes, wheels * BrakeStrain);
            systems.Strain(BusSystem.Engine, Rise(BusZone.RearBody) * EngineStrain);
        }

        /// <summary>The front-wheel angle the body damage alone pulls to, degrees, positive right.</summary>
        public float PullDeg => Handling(null).SteerPullDeg;

        void Wheel(BusZone zone, float side, bool front, ref BusHandling h)
        {
            int level = Level(zone);
            if (level < 2) return;
            bool heavy = level == 3;
            h.SteerPullDeg += side * (heavy ? 1.6f : 0.7f);
            h.Grip -= heavy ? 0.12f : 0.05f;
            h.Damping -= heavy ? 0.35f : 0.15f;
            if (heavy) h.Brakes -= front ? 0.15f : 0.1f;
        }

        /// <summary>The message a host sends: the zones in whole points, the zone its mechanic's button would mend next, then the panes.</summary>
        public const int WireBytes = ZoneCount + 1 + BusGlazing.PaneCount;
        /// <summary>The length a host without panes sends.</summary>
        public const int ZoneWireBytes = ZoneCount + 1;
        public const int NoZone = 255;

        public byte[] EncodeWire(int nextZone = NoZone)
        {
            var bytes = new byte[WireBytes];
            for (int i = 0; i < ZoneCount; i++) bytes[i] = (byte)Math.Floor(_points[i]);
            bytes[ZoneCount] = (byte)(nextZone >= 0 && nextZone < ZoneCount ? nextZone : NoZone);
            for (int i = 0; i < BusGlazing.PaneCount; i++) bytes[ZoneWireBytes + i] = (byte)Math.Floor(_panes[i]);
            return bytes;
        }

        /// <summary>Anything malformed is refused as a whole and changes nothing.</summary>
        public bool DecodeWire(byte[] bytes, out int nextZone)
        {
            nextZone = NoZone;
            if (bytes == null || bytes.Length != WireBytes && bytes.Length != ZoneWireBytes) return false;
            for (int i = 0; i < bytes.Length; i++) if (i != ZoneCount && bytes[i] > Max) return false;
            if (bytes[ZoneCount] >= ZoneCount && bytes[ZoneCount] != NoZone) return false;
            for (int i = 0; i < ZoneCount; i++) _points[i] = bytes[i];
            nextZone = bytes[ZoneCount];
            if (bytes.Length == ZoneWireBytes) PanesFromZones();
            else for (int i = 0; i < BusGlazing.PaneCount; i++) _panes[i] = bytes[ZoneWireBytes + i];
            return true;
        }

        /// <summary>One bus's zones as a single line of whole points.</summary>
        public string Write() => string.Join(",", _points.Select(p => ((int)Math.Floor(p)).ToString(CultureInfo.InvariantCulture)));

        /// <summary>A shorter list (an older save) leaves the later zones sound; anything malformed is refused as a whole.</summary>
        public bool Read(string text)
        {
            if (!TryParsePoints(text, ZoneCount, out var read)) return false;
            Array.Copy(read, _points, ZoneCount);
            Array.Clear(_panes, 0, _panes.Length);
            return true;
        }
    }

    /// <summary>The body damage of every bus of the company, by the bus's id: one more named field of the company save.</summary>
    public sealed class BusBodyBooks
    {
        const int MostBuses = 32;
        readonly SortedDictionary<string, string> _buses = new SortedDictionary<string, string>(StringComparer.Ordinal);
        readonly SortedDictionary<string, string> _glass = new SortedDictionary<string, string>(StringComparer.Ordinal);

        static bool Name(string bus) => !string.IsNullOrEmpty(bus) && bus.IndexOfAny(new[] { ':', ';', ',', '|', '\n', '\r' }) < 0;

        /// <summary>Puts this bus's recorded damage into <paramref name="body"/>; a bus without a record is sound.</summary>
        public void Load(string bus, BusBodyDamage body)
        {
            if (!Name(bus) || !_buses.TryGetValue(bus, out var line) || !body.Read(line)) { body.RepairAll(); return; }
            if (!_glass.TryGetValue(bus, out var panes) || !body.ReadPanes(panes)) body.PanesFromZones();
        }

        public void Store(string bus, BusBodyDamage body)
        {
            if (!Name(bus) || !_buses.ContainsKey(bus) && _buses.Count >= MostBuses) return;
            _buses[bus] = body.Write();
            _glass[bus] = body.WritePanes();
        }

        public string Write() => "1|" + string.Join(";", _buses.Select(p => p.Key + ":" + p.Value));

        /// <summary>The panes are a second field of the company save, so that an older build still reads the zones.</summary>
        public string WriteGlass() => "1|" + string.Join(";", _glass.Select(p => p.Key + ":" + p.Value));

        /// <summary>Takes in the panes; anything malformed is refused as a whole.</summary>
        public bool ReadGlass(string text)
        {
            if (text == null || !text.StartsWith("1|", StringComparison.Ordinal)) return false;
            var read = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var item in text.Substring(2).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = item.Split(':');
                if (p.Length != 2 || !Name(p[0]) || read.ContainsKey(p[0]) || read.Count >= MostBuses || !new BusBodyDamage().ReadPanes(p[1])) return false;
                read[p[0]] = p[1];
            }
            _glass.Clear();
            foreach (var p in read) _glass[p.Key] = p.Value;
            return true;
        }

        public static bool TryParse(string text, out BusBodyBooks books)
        {
            books = null;
            if (text == null || !text.StartsWith("1|", StringComparison.Ordinal)) return false;
            var result = new BusBodyBooks();
            foreach (var item in text.Substring(2).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = item.Split(':');
                if (p.Length != 2 || !Name(p[0]) || result._buses.ContainsKey(p[0]) || result._buses.Count >= MostBuses || !new BusBodyDamage().Read(p[1])) return false;
                result._buses[p[0]] = p[1];
            }
            books = result;
            return true;
        }
    }
}
