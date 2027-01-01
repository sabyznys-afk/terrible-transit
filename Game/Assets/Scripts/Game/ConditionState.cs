using TerribleTransit.Economy;
using TerribleTransit.Net;

namespace TerribleTransit.Game
{
    /// <summary>The last thing that happened while the bus was made ready, told on every screen.</summary>
    public enum ConditionEvent : byte { None, Picked, CheckedOk, FoundFault, Fixed, NoMoney, LeftUnready }

    /// <summary>Everything a screen shows about the bus's condition. The host fills it; a client gets it in <c>NetExtras.Condition</c>.</summary>
    public sealed class ConditionState
    {
        /// <summary>The shift was started from the depot: the bus is the company's own and is looked after.</summary>
        public bool Active;
        /// <summary>Bit per litter spot still lying.</summary>
        public byte Litter;
        /// <summary>Bit per system that has been checked.</summary>
        public byte Checked;
        /// <summary>Wear of each system, 0..100, as found before the shift.</summary>
        public readonly byte[] Wear = new byte[BusCondition.Systems];
        public byte EventSeq;
        public ConditionEvent Event;
        /// <summary>The system the event is about.</summary>
        public byte EventSystem;

        public const byte AllChecked = (1 << BusCondition.Systems) - 1;

        public bool IsChecked(int system) => (Checked & (1 << system)) != 0;
        public bool Faulty(int system) => Wear[system] >= BusCondition.FaultAt;
        public int ChecksDone => BusCondition.CountBits(Checked);
        public int OpenFaults
        {
            get { int n = 0; for (int i = 0; i < BusCondition.Systems; i++) if (IsChecked(i) && Faulty(i)) n++; return n; }
        }
        /// <summary>Clean, every system checked and nothing found that is still broken.</summary>
        public bool Ready => Litter == 0 && Checked == AllChecked && OpenFaults == 0;

        public byte[] Encode()
        {
            var w = new ByteWriter();
            w.U8((byte)(Active ? 1 : 0)); w.U8(Litter); w.U8(Checked);
            for (int i = 0; i < Wear.Length; i++) w.U8(Wear[i]);
            w.U8(EventSeq); w.U8((byte)Event); w.U8(EventSystem);
            return w.ToArray();
        }

        /// <summary>Takes the message over as a whole; false (and nothing changed) for anything malformed.</summary>
        public bool Decode(byte[] data)
        {
            var r = new ByteReader(data);
            byte flags = r.U8(), litter = r.U8(), done = r.U8();
            var wear = new byte[BusCondition.Systems];
            for (int i = 0; i < wear.Length; i++) wear[i] = r.U8();
            byte seq = r.U8(), what = r.U8(), system = r.U8();
            if (!r.Ok || !r.AtEnd || flags > 1 || litter >= 1 << BusCondition.LitterSpots || done > AllChecked
                || what > (byte)ConditionEvent.LeftUnready || system >= BusCondition.Systems) return false;
            foreach (byte v in wear) if (v > 100) return false;
            Active = flags == 1; Litter = litter; Checked = done;
            wear.CopyTo(Wear, 0);
            EventSeq = seq; Event = (ConditionEvent)what; EventSystem = system;
            return true;
        }
    }
}
