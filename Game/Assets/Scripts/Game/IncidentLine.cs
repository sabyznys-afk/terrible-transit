using TerribleTransit.Contracts;

namespace TerribleTransit.Game
{
    /// <summary>One incident as the HUD needs it: localisation keys, not text.</summary>
    public readonly struct IncidentLine
    {
        public readonly string NameKey, ActionKey;
        public readonly float SecondsLeft;          // before ignoring it costs something; 0 once it has
        public readonly StationId Who;              // the role that is quickest
        public readonly bool Urgent;                // past its patience
        public IncidentLine(string nameKey, string actionKey, float secondsLeft, StationId who, bool urgent)
        { NameKey = nameKey; ActionKey = actionKey; SecondsLeft = secondsLeft; Who = who; Urgent = urgent; }
    }
}
