using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TerribleTransit.Economy
{
    // One more named field of the company save (DR-0035): what each bus carries from one shift to the next.

    /// <summary>The state a bus is left in: litter on the floor and the wear of its systems. All numbers are PROVISIONAL.</summary>
    public sealed class BusCondition
    {
        /// <summary>Places on the cabin floor where litter can lie.</summary>
        public const int LitterSpots = 6;
        /// <summary>The bus damage systems, in the order of <c>Sim.BusSystem</c>.</summary>
        public const int Systems = 5;
        public const float WearMax = 100f;
        /// <summary>Wear carried into the next shift stops short of failure: the bus starts weak, never broken.</summary>
        public const float CarriedWearMax = 55f;
        /// <summary>From this wear on an inspection reports a fault that can be fixed.</summary>
        public const float FaultAt = 15f;
        public const int FixBase = 15;
        public const float FixPerWear = 1.2f;
        /// <summary>One piece of litter for this many passengers carried.</summary>
        public const int PassengersPerLitter = 6;

        static readonly int[] DropOrder = { 2, 4, 0, 5, 1, 3 };

        /// <summary>Bit i: litter lies at spot i.</summary>
        public byte Litter;
        readonly float[] _wear = new float[Systems];

        public float Wear(int system) => system >= 0 && system < Systems ? _wear[system] : 0f;

        public void SetWear(int system, float wear)
        {
            if (system < 0 || system >= Systems || float.IsNaN(wear)) return;
            _wear[system] = Math.Max(0f, Math.Min(CarriedWearMax, wear));
        }

        public bool Faulty(int system) => Wear(system) >= FaultAt;
        public int FixCost(int system) => Faulty(system) ? CostFor((int)Math.Round(Wear(system))) : 0;
        /// <summary>The price of putting right a system worn this much (whole percent, as the screens show it).</summary>
        public static int CostFor(int wearPercent) => FixBase + (int)Math.Round(wearPercent * FixPerWear);

        public int LitterCount => CountBits(Litter);
        public static int CountBits(int mask) { int n = 0; for (; mask > 0; mask >>= 1) n += mask & 1; return n; }

        /// <summary>Passengers leave litter behind: at least one piece for any load, never more than there are spots.</summary>
        public void LeaveLitter(int passengers)
        {
            if (passengers <= 0) return;
            int pieces = Math.Max(1, passengers / PassengersPerLitter);
            foreach (int spot in DropOrder)
            {
                if (pieces <= 0) break;
                if ((Litter & (1 << spot)) != 0) continue;
                Litter |= (byte)(1 << spot); pieces--;
            }
        }

        public void Pick(int spot) { if (spot >= 0 && spot < LitterSpots) Litter &= (byte)~(1 << spot); }
    }

    /// <summary>The condition of every bus of the company, by the bus's id.</summary>
    public sealed class BusConditions
    {
        const int MostBuses = 32;
        readonly SortedDictionary<string, BusCondition> _buses = new SortedDictionary<string, BusCondition>(StringComparer.Ordinal);

        /// <summary>The bus's condition; a bus never used is clean and unworn.</summary>
        public BusCondition Of(string bus)
        {
            if (bus == null || bus.IndexOfAny(new[] { ':', ';', ',', '|', '\n', '\r' }) >= 0 || bus.Length == 0) return new BusCondition();
            if (_buses.TryGetValue(bus, out var c)) return c;
            c = new BusCondition();
            if (_buses.Count < MostBuses) _buses[bus] = c;
            return c;
        }

        public string Write() => "1|" + string.Join(";", _buses.Select(p =>
            p.Key + ":" + p.Value.Litter.ToString(CultureInfo.InvariantCulture) + ":" +
            string.Join(",", Enumerable.Range(0, BusCondition.Systems).Select(i => p.Value.Wear(i).ToString("0.##", CultureInfo.InvariantCulture)))));

        /// <summary>A damaged field is refused as a whole.</summary>
        public static bool TryParse(string text, out BusConditions conditions)
        {
            conditions = null;
            if (text == null || !text.StartsWith("1|", StringComparison.Ordinal)) return false;
            var result = new BusConditions();
            foreach (var item in text.Substring(2).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = item.Split(':');
                if (p.Length != 3 || p[0].Length == 0 || result._buses.Count >= MostBuses || result._buses.ContainsKey(p[0])) return false;
                if (!byte.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out byte litter) || litter >= 1 << BusCondition.LitterSpots) return false;
                var wear = p[2].Split(',');
                if (wear.Length != BusCondition.Systems) return false;
                var c = new BusCondition { Litter = litter };
                for (int i = 0; i < wear.Length; i++)
                {
                    if (!float.TryParse(wear[i], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float v) || !(v >= 0f && v <= BusCondition.WearMax)) return false;     // written so that NaN is refused too
                    c.SetWear(i, v);
                }
                result._buses[p[0]] = c;
            }
            conditions = result;
            return true;
        }
    }
}
