using System.Collections.Generic;
using TerribleTransit.Economy;
using TerribleTransit.Net;

namespace TerribleTransit.Game
{
    public enum NozzleState : byte { Holstered = 0, Held = 1, Inserted = 2 }

    /// <summary>The last thing that happened with the fuel, told on every screen.</summary>
    public enum FuelEvent : byte { None, HoseBack, Full, NoMoney, Low, Empty, Called, Delivered, DeliveredFree, NozzleOut }

    /// <summary>Everything a screen shows about fuel. The host fills it; a client gets it in the host message <c>NetExtras.Fuel</c>.</summary>
    public sealed class FuelState
    {
        public const int MostLines = 3;

        /// <summary>Fuel is bought in this shift (it was started from the depot).</summary>
        public bool Metered;
        public bool Pumping, PullUp;
        public NozzleState Nozzle;
        public ulong Holder;
        /// <summary>The pump the bus stands at (or whose nozzle is out): 0 none, 1 where the shift started, 2 the fuel stop.</summary>
        public byte Point;
        public float Percent, TankLitres, Litres, RangeKm, DeliveryIn = -1f, ToStopM = -1f;
        public int Cost, Money;
        public byte EventSeq;
        public FuelEvent Event;
        /// <summary>The newest lines of the company's ledger, oldest first (their keys do not travel).</summary>
        public readonly List<LedgerEntry> Recent = new List<LedgerEntry>();

        public byte[] Encode()
        {
            var w = new ByteWriter();
            w.U8((byte)((Metered ? 1 : 0) | (Pumping ? 2 : 0) | (PullUp ? 4 : 0))); w.U8((byte)Nozzle); w.U64(Holder); w.U8(Point);
            w.F32(Percent); w.F32(TankLitres); w.F32(Litres); w.F32(RangeKm); w.F32(DeliveryIn); w.F32(ToStopM);
            w.I32(Cost); w.I32(Money); w.U8(EventSeq); w.U8((byte)Event);
            w.U8((byte)Recent.Count);
            foreach (var e in Recent) { w.U8((byte)e.Kind); w.I32(e.Amount); }
            return w.ToArray();
        }

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        /// <summary>Takes the message over as a whole; false (and nothing changed) for anything malformed.</summary>
        public bool Decode(byte[] data)
        {
            var r = new ByteReader(data);
            byte flags = r.U8(), nozzle = r.U8(); ulong holder = r.U64(); byte point = r.U8();
            float percent = r.F32(), tank = r.F32(), litres = r.F32(), range = r.F32(), delivery = r.F32(), toStop = r.F32();
            int cost = r.I32(), money = r.I32(); byte seq = r.U8(), what = r.U8(), count = r.U8();
            if (!r.Ok || flags > 7 || nozzle > (byte)NozzleState.Inserted || point > 2 || what > (byte)FuelEvent.NozzleOut || count > MostLines) return false;
            if (!(Finite(percent) && Finite(tank) && Finite(litres) && Finite(range) && Finite(delivery) && Finite(toStop))) return false;
            var lines = new List<LedgerEntry>(count);
            for (int i = 0; i < count; i++)
            {
                byte kind = r.U8(); int amount = r.I32();
                if (kind < (byte)LedgerKind.Fare || kind > (byte)LedgerKind.Maintenance) return false;
                lines.Add(new LedgerEntry { Kind = (LedgerKind)kind, Amount = amount });
            }
            if (!r.Ok || !r.AtEnd) return false;
            Metered = (flags & 1) != 0; Pumping = (flags & 2) != 0; PullUp = (flags & 4) != 0;
            Nozzle = (NozzleState)nozzle; Holder = holder; Point = point;
            Percent = percent; TankLitres = tank; Litres = litres; RangeKm = range; DeliveryIn = delivery; ToStopM = toStop;
            Cost = cost; Money = money; EventSeq = seq; Event = (FuelEvent)what;
            Recent.Clear(); Recent.AddRange(lines);
            return true;
        }
    }
}
