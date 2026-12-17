using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Passengers;

namespace TerribleTransit.Recovery
{
    /// <summary>One passenger the crew should see to: what is wrong, who can fix it and how urgent it is.</summary>
    public struct NeedsEntry
    {
        public int PassengerId;
        /// <summary>String-table key of the worst unmet need (Need.LabelKey).</summary>
        public string LabelKey;
        public StationId Helper;
        public float Urgency;
    }

    /// <summary>
    /// F-080 Needs Board logic on top of the D06 rows: only passengers with an unmet need, one entry each (their worst need),
    /// most urgent first, ties by passenger id. The weights are PROVISIONAL.
    /// </summary>
    public static class NeedsTriage
    {
        public const float AgitatedWeight = 1f, UnmetWeight = 0.5f;

        public static StationId HelperFor(string worldKey)
        {
            switch (worldKey)
            {
                case "bus.speed": case "bus.lurch": return StationId.Driver;
                case "bus.noise": return StationId.Entertainer;
                case "bus.door_jammed": case "bus.ramp_deployed": return StationId.DoorOperator;
                default: return StationId.Supervisor;
            }
        }

        public static List<NeedsEntry> Rank(IReadOnlyList<NeedsBoardRow> rows)
        {
            var list = new List<NeedsEntry>();
            if (rows == null) return list;
            foreach (var row in rows)
            {
                int worst = -1;
                for (int i = 0; i < row.Needs.Count; i++)
                    if (!row.Needs[i].Met && (worst < 0 || row.Needs[i].Satisfaction01 < row.Needs[worst].Satisfaction01)) worst = i;
                if (worst < 0) continue;
                var need = row.Needs[worst];
                float urgency = 1f - row.Mood + (row.State == PassengerState.Agitated ? AgitatedWeight : 0f) + UnmetWeight * (1f - need.Satisfaction01);
                list.Add(new NeedsEntry { PassengerId = row.PassengerId, LabelKey = need.LabelKey, Helper = HelperFor(need.WorldKey), Urgency = urgency });
            }
            list.Sort((a, b) => { int c = b.Urgency.CompareTo(a.Urgency); return c != 0 ? c : a.PassengerId.CompareTo(b.PassengerId); });
            return list;
        }
    }
}
