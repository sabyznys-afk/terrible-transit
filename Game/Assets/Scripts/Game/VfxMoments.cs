using System.Collections.Generic;
using TerribleTransit.Stations;

namespace TerribleTransit.Game
{
    /// <summary>
    /// J11: the one-shot damage and comic effects of things that happen to the bus and its riders, read from the shift view (so host and
    /// client see the same) plus the number of suitcases in the air. Pure; it keeps what it saw last and reports what is new. The first
    /// read after <see cref="Reset"/> reports nothing. Candidate choices, nobody has seen them play.
    /// </summary>
    public sealed class VfxMoments
    {
        // effect ids are built from their family: written whole they would read as string keys to the English-table check
        const string Comic = "vfx.comic.", Dmg = "vfx.dmg.";
        public const string RoadHit = Dmg + "hit_small";
        public const string FuseBlows = Dmg + "fuse_blow";
        public const string TyreBursts = Dmg + "tyre_burst";
        public const string SteamVents = Dmg + "steam_vent";
        public const string LuggageLost = Dmg + "luggage_thump";
        public const string DoorJams = Dmg + "door_slam";
        public const string RiderFalls = Comic + "pow";
        public const string BagHits = Comic + "bonk";
        public const string LightsFail = Comic + "zap";
        public const string BagLands = Comic + "splat";

        bool _primed, _fuse, _hot, _flat, _jammed, _dark;
        int _roofLost, _knocks, _falls, _hits, _airborne;
        readonly List<string> _now = new List<string>();

        public void Reset() => _primed = false;

        /// <summary>The effects that are due since the last read. The list is reused by the next call.</summary>
        public IReadOnlyList<string> Read(ShiftView v, int bagsAirborne)
        {
            _now.Clear();
            if (v.AwaitingHost) { _primed = false; return _now; }
            bool flat = v.Tyres <= 0f, jammed = v.Door == DoorState.Jammed, dark = (v.Broken & (1 << (int)TerribleTransit.Sim.BusSystem.Lights)) != 0;
            if (_primed)
            {
                // only the two road hazards strike the bus itself; a rush hour, a fuse and a tyre are shown by what they cause
                if (v.RoadHits > _hits && (v.LastHitKind == (byte)ShiftEventKind.Pothole || v.LastHitKind == (byte)ShiftEventKind.LowBridge)) _now.Add(RoadHit);
                if (v.FuseBlown && !_fuse) _now.Add(FuseBlows);
                if (flat && !_flat) _now.Add(TyreBursts);
                if (v.Overheating && !_hot) _now.Add(SteamVents);
                if (v.RoofLost > _roofLost) _now.Add(LuggageLost);
                if (jammed && !_jammed) _now.Add(DoorJams);
                if (v.BagKnocks > _knocks) _now.Add(BagHits);
                else if (v.Tumbles > _falls) _now.Add(RiderFalls);       // a fall a suitcase did not cause
                if (dark && !_dark) _now.Add(LightsFail);
                if (bagsAirborne < _airborne) _now.Add(BagLands);
            }
            _primed = true;
            _fuse = v.FuseBlown; _hot = v.Overheating; _flat = flat; _jammed = jammed; _dark = dark;
            _roofLost = v.RoofLost; _knocks = v.BagKnocks; _falls = v.Tumbles; _hits = v.RoadHits; _airborne = bagsAirborne;
            return _now;
        }
    }
}
