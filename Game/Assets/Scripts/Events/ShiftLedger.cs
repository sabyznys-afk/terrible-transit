using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Events
{
    /// <summary>One finished event or decision, as a line of the shift's account.</summary>
    public struct LedgerLine
    {
        public string Id; public bool Decision; public bool Good;
        public float Delay; public int Money, Reputation, Safety;
    }

    /// <summary>
    /// What the shift's events came to. The host's numbers; the career side reads them (or listens to Recorded) and books what it
    /// wants: nothing here spends money or changes rank.
    /// </summary>
    public sealed class ShiftLedger
    {
        readonly List<LedgerLine> _lines = new List<LedgerLine>();
        public IReadOnlyList<LedgerLine> Lines => _lines;
        /// <summary>Schedule seconds lost (negative = ahead).</summary>
        public float DelaySeconds { get; private set; }
        public int Money { get; private set; }
        public int Reputation { get; private set; }
        public int Safety { get; private set; }
        public event Action<LedgerLine> Recorded;

        public void Record(RunningDecision d)
        {
            if (d == null || d.Result == DecisionResult.Aborted || d.Result == DecisionResult.None) return;
            var c = d.Outcome;
            Add(new LedgerLine { Id = d.Spec.Id, Decision = true, Good = d.Result == DecisionResult.Done, Delay = c.Delay, Money = c.Money, Reputation = c.Reputation, Safety = c.Safety });
        }

        /// <summary>The 36 station events: sorted out is good for the name, lost costs by what broke down. PROVISIONAL.</summary>
        public void Record(RunningEvent e)
        {
            if (e == null || e.Result != EventResult.Resolved && e.Result != EventResult.Failed) return;
            var line = new LedgerLine { Id = e.Spec.Id, Good = e.Result == EventResult.Resolved, Reputation = 1 };
            if (!line.Good)
            {
                line.Reputation = -1;
                switch (e.Spec.Station)
                {
                    case StationId.Driver: line.Safety = -2; break;
                    case StationId.Mechanic: line.Safety = -1; line.Delay = 15f; break;
                    case StationId.RoofOperator: line.Safety = -1; line.Money = -5; break;
                    case StationId.Conductor: line.Money = -4; break;
                    case StationId.DoorOperator: line.Safety = -1; break;
                    default: line.Reputation = -2; break;
                }
            }
            Add(line);
        }

        public void Clear() { _lines.Clear(); DelaySeconds = 0f; Money = Reputation = Safety = 0; }

        void Add(in LedgerLine l)
        {
            _lines.Add(l);
            DelaySeconds += l.Delay; Money += l.Money; Reputation += l.Reputation; Safety += l.Safety;
            Recorded?.Invoke(l);
        }
    }
}
