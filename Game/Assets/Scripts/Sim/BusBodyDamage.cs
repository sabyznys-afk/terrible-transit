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
    public sealed class BusBodyDamage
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

        readonly float[] _points = new float[ZoneCount];

        public float Points(BusZone zone) => _points[(int)zone];
        /// <summary>0 sound, 1 scratched, 2 dented or cracked, 3 broken or hanging.</summary>
        public int Level(BusZone zone) => LevelOf(_points[(int)zone]);
        public static int LevelOf(float points) => points >= HeavyAt ? 3 : points >= MediumAt ? 2 : points >= LightAt ? 1 : 0;
        public bool Any { get { foreach (float p in _points) if (p >= LightAt) return true; return false; } }
        public int DamagedZones { get { int n = 0; foreach (float p in _points) if (p >= LightAt) n++; return n; } }
        /// <summary>Health the body damage takes off, 0 to 1.</summary>
        public float Loss01 => Math.Min(1f, _points.Sum() / LossAt);

        public void Add(BusZone zone, float points)
        {
            if (points > 0f && !float.IsInfinity(points)) _points[(int)zone] = Math.Min(Max, _points[(int)zone] + points);
        }
        public void Set(BusZone zone, float points)
        {
            if (!float.IsNaN(points)) _points[(int)zone] = Math.Max(0f, Math.Min(Max, points));
        }
        public void CopyFrom(BusBodyDamage other) { if (other != null) Array.Copy(other._points, _points, ZoneCount); }
        public void RepairAll() => Array.Clear(_points, 0, ZoneCount);

        /// <summary>Points of a hit at this speed across the surface, before the zone's weight: about 18 at 10 km/h, 73 at 30 km/h.</summary>
        public static float HitPoints(float closingMps) => !(closingMps > HarmlessMps) ? 0f : Math.Min(Max, (closingMps - HarmlessMps) * 10f);

        /// <summary>The price of putting one zone right, whole cash.</summary>
        public static int PriceOf(BusZone zone, float points)
        {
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

        /// <summary>One bus's zones as a single line of whole points.</summary>
        public string Write() => string.Join(",", _points.Select(p => ((int)Math.Round(p)).ToString(CultureInfo.InvariantCulture)));

        /// <summary>A shorter list (an older save) leaves the later zones sound; anything malformed is refused as a whole.</summary>
        public bool Read(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            var parts = text.Split(',');
            if (parts.Length > ZoneCount) return false;
            var read = new float[ZoneCount];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out int v) || v > Max) return false;
                read[i] = v;
            }
            Array.Copy(read, _points, ZoneCount);
            return true;
        }
    }

    /// <summary>The body damage of every bus of the company, by the bus's id: one more named field of the company save.</summary>
    public sealed class BusBodyBooks
    {
        const int MostBuses = 32;
        readonly SortedDictionary<string, string> _buses = new SortedDictionary<string, string>(StringComparer.Ordinal);

        static bool Name(string bus) => !string.IsNullOrEmpty(bus) && bus.IndexOfAny(new[] { ':', ';', ',', '|', '\n', '\r' }) < 0;

        /// <summary>Puts this bus's recorded damage into <paramref name="body"/>; a bus without a record is sound.</summary>
        public void Load(string bus, BusBodyDamage body)
        {
            if (!Name(bus) || !_buses.TryGetValue(bus, out var line) || !body.Read(line)) body.RepairAll();
        }

        public void Store(string bus, BusBodyDamage body)
        {
            if (Name(bus) && (_buses.ContainsKey(bus) || _buses.Count < MostBuses)) _buses[bus] = body.Write();
        }

        public string Write() => "1|" + string.Join(";", _buses.Select(p => p.Key + ":" + p.Value));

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
