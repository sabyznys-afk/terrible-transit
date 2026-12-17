using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.UI
{
    /// <summary>One passenger's most urgent unmet need, as ranked by the Recovery lane (NeedsTriage.Rank). Plain copy so the UI assembly needs no reference to it.</summary>
    public readonly struct NeedsBoardItem
    {
        public readonly int PassengerId; public readonly string NeedLabelKey; public readonly StationId Helper; public readonly float Urgency;
        public NeedsBoardItem(int passengerId, string needLabelKey, StationId helper, float urgency) { PassengerId = passengerId; NeedLabelKey = needLabelKey; Helper = helper; Urgency = urgency; }
    }

    public enum NeedsUrgency { Low, Medium, High }

    /// <summary>One visible row: the keys and arguments the view formats. Nothing here is display text.</summary>
    public readonly struct NeedsBoardRowView
    {
        public readonly int PassengerId; public readonly string NeedLabelKey, HelperRoleKey; public readonly StationId Helper; public readonly NeedsUrgency Urgency; public readonly bool ForMyStation;
        public NeedsBoardRowView(int passengerId, string needLabelKey, StationId helper, string helperRoleKey, NeedsUrgency urgency, bool forMyStation)
        { PassengerId = passengerId; NeedLabelKey = needLabelKey; Helper = helper; HelperRoleKey = helperRoleKey; Urgency = urgency; ForMyStation = forMyStation; }
    }

    /// <summary>
    /// Needs Board view-model (F-080, F03): the first MaxRows ranked items, how many more there are, and which rows the local player's station can fix
    /// (those are floated to the top, order otherwise kept). Pure C#, engine-free. Thresholds and row count are PROVISIONAL.
    /// </summary>
    public sealed class NeedsBoardModel
    {
        public const int MaxRows = 3;
        public const float MediumUrgency = 0.8f, HighUrgency = 1.5f;

        readonly List<NeedsBoardRowView> _rows = new List<NeedsBoardRowView>();
        public IReadOnlyList<NeedsBoardRowView> Rows => _rows;
        public int Overflow { get; private set; }
        public bool IsEmpty => _rows.Count == 0;
        public int Version { get; private set; }

        public static string RoleKey(StationId s)
        {
            switch (s)
            {
                case StationId.Driver: return "hud.role.driver";
                case StationId.Navigator: return "hud.role.navigator";
                case StationId.Conductor: return "hud.role.conductor";
                case StationId.DoorOperator: return "hud.role.door";
                case StationId.Mechanic: return "hud.role.mechanic";
                case StationId.RoofOperator: return "hud.role.roof";
                case StationId.Entertainer: return "hud.role.entertainer";
                default: return "hud.role.supervisor";
            }
        }

        public static NeedsUrgency BandOf(float urgency) => float.IsNaN(urgency) || urgency < MediumUrgency ? NeedsUrgency.Low : urgency < HighUrgency ? NeedsUrgency.Medium : NeedsUrgency.High;

        /// <summary>Rebuilds the rows. items must already be ranked most urgent first (NeedsTriage.Rank). myStations: stations the local player holds (may be empty).</summary>
        public void Update(IReadOnlyList<NeedsBoardItem> items, IReadOnlyList<StationId> myStations)
        {
            _rows.Clear(); Overflow = 0; Version++;
            if (items == null || items.Count == 0) return;
            var mine = new List<NeedsBoardItem>(); var rest = new List<NeedsBoardItem>();
            foreach (var it in items)
            {
                bool m = false;
                if (myStations != null) foreach (var s in myStations) if (s == it.Helper) { m = true; break; }
                (m ? mine : rest).Add(it);
            }
            int shown = 0;
            foreach (var list in new[] { mine, rest })
                foreach (var it in list)
                {
                    if (shown >= MaxRows) { Overflow++; continue; }
                    _rows.Add(new NeedsBoardRowView(it.PassengerId, it.NeedLabelKey, it.Helper, RoleKey(it.Helper), BandOf(it.Urgency), ReferenceEquals(list, mine)));
                    shown++;
                }
        }
    }
}
