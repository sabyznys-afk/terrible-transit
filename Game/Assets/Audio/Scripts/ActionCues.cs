using System.Collections.Generic;

namespace TerribleTransit.Audio
{
    /// <summary>One passenger as the sound cues need them. State: 0 boarding, 1 seated, 2 standing, 3 agitated, 4 alighted.</summary>
    public struct CuePassenger { public int Id; public string Archetype; public int State; public bool Aboard; }

    /// <summary>What a screen knows about the shift, reduced to what makes a sound. Filled by the game from its ShiftView, so host and client agree.</summary>
    public sealed class CueSnapshot
    {
        public bool Dispute, FuseBlown, Overheating, DoorJammed, Promoted, Failed;
        public float Heat, Fuel, Tyres;
        public int Music;                  // 0 off, 1 radio, 2 karaoke, 3 PA
        public int Delivered, Fares, Missed, FareQueue, DisputesLost, RoofItems, Unstrapped, RoofLost, Stamps, Stars, NextStop = -1, BagKnocks, LastKnockId;
        public int RoadWarnings, RoadHits, RoadAvoids; public string LastWarnKind, LastHitKind;      // ShiftEventKind names
        public int CrewedStations;         // one bit per station
        public readonly List<CuePassenger> Passengers = new List<CuePassenger>();
    }

    /// <summary>A sound to play: an action id from the catalogue, and the passenger it comes from (-1: none).</summary>
    public struct ActionCue
    {
        public string Id; public int Passenger;
        public ActionCue(string id, int passenger = -1) { Id = id; Passenger = passenger; }
    }

    /// <summary>
    /// H02/H04: turns changes between two snapshots into catalogue action ids. The first snapshot after <see cref="Reset"/> (or after a
    /// counter went down: a new shift) only sets the baseline. Passenger barks are spaced out so a full bus does not become a wall of voices.
    /// </summary>
    public sealed class ActionCueReader
    {
        public const float BarkGapSeconds = 1.5f;
        public const int Seated = 1, Standing = 2, Agitated = 3, Alighted = 4;

        sealed class Was
        {
            public bool Dispute, FuseBlown, Overheating, DoorJammed, Promoted; public float Heat, Fuel, Tyres;
            public int Music, Delivered, Fares, Missed, FareQueue, DisputesLost, RoofItems, Unstrapped, RoofLost, Stamps, Stars, NextStop, BagKnocks, Warn, Hit, Avoid, Crewed;
        }

        readonly Was _was = new Was(); bool _has; float _barkWait;
        Dictionary<int, CuePassenger> _riders = new Dictionary<int, CuePassenger>(), _seen = new Dictionary<int, CuePassenger>();

        public void Reset() { _has = false; _barkWait = 0f; _riders.Clear(); }

        public void Read(CueSnapshot s, float dt, List<ActionCue> into)
        {
            if (_barkWait > 0f && dt > 0f) _barkWait -= dt;
            if (_has && (s.Delivered < _was.Delivered || s.Missed < _was.Missed || s.Fares < _was.Fares || s.DisputesLost < _was.DisputesLost
                || s.Stars < _was.Stars || s.RoofLost < _was.RoofLost || s.BagKnocks < _was.BagKnocks
                || s.RoadWarnings < _was.Warn || s.RoadHits < _was.Hit || s.RoadAvoids < _was.Avoid)) Reset();
            bool live = _has;
            if (live) Changes(s, into);
            Passengers(s, live, into);
            var w = _was;
            w.Dispute = s.Dispute; w.FuseBlown = s.FuseBlown; w.Overheating = s.Overheating; w.DoorJammed = s.DoorJammed; w.Promoted = s.Promoted;
            w.Heat = s.Heat; w.Fuel = s.Fuel; w.Tyres = s.Tyres; w.Music = s.Music; w.Delivered = s.Delivered; w.Fares = s.Fares; w.Missed = s.Missed;
            w.FareQueue = s.FareQueue; w.DisputesLost = s.DisputesLost; w.RoofItems = s.RoofItems; w.Unstrapped = s.Unstrapped; w.RoofLost = s.RoofLost;
            w.Stamps = s.Stamps; w.Stars = s.Stars; w.NextStop = s.NextStop; w.BagKnocks = s.BagKnocks; w.Warn = s.RoadWarnings; w.Hit = s.RoadHits; w.Avoid = s.RoadAvoids; w.Crewed = s.CrewedStations;
            _has = true;
        }

        void Changes(CueSnapshot s, List<ActionCue> into)
        {
            var w = _was;
            void Add(string id) => into.Add(new ActionCue(id));
            if (s.RoadWarnings > w.Warn && s.LastWarnKind != null) Add(AudioActionIds.RoadEvent(s.LastWarnKind, "warn"));
            if (s.RoadHits > w.Hit && s.LastHitKind != null) Add(AudioActionIds.RoadEvent(s.LastHitKind, "hit"));
            if (s.RoadAvoids > w.Avoid && s.LastHitKind != null) Add(AudioActionIds.RoadEvent(s.LastHitKind, "avoid"));
            if (s.DoorJammed && !w.DoorJammed) Add("sfx.station.door.jammed");

            if (s.DisputesLost > w.DisputesLost) Add("sfx.station.conductor.dispute_escalate");
            else if (w.Dispute && !s.Dispute) Add("sfx.station.conductor.dispute_resolve");
            else if (s.FareQueue < w.FareQueue) Add("sfx.station.conductor.ticket_serve");
            if (s.Dispute && !w.Dispute) Add("sfx.station.conductor.dispute_open");

            if (s.FuseBlown != w.FuseBlown) Add(s.FuseBlown ? "sfx.station.mechanic.fault_fuse" : "sfx.station.mechanic.replace_fuse");
            if (s.Overheating && !w.Overheating) Add("sfx.station.mechanic.fault_overheat");
            if (s.Heat <= w.Heat - 10f) Add("sfx.station.mechanic.cool");
            if (s.Fuel >= w.Fuel + 5f) Add("sfx.station.mechanic.refuel");
            if (s.Tyres <= 0f && w.Tyres > 0f) Add("sfx.station.mechanic.fault_tyre");
            if (s.Tyres >= w.Tyres + 10f) Add("sfx.station.mechanic.replace_tyre");

            if (s.RoofItems > w.RoofItems) Add("sfx.station.roof.load");
            if (s.RoofLost > w.RoofLost) Add("sfx.station.roof.item_lost");
            else if (s.RoofItems < w.RoofItems) Add("sfx.station.roof.unload");
            else if (s.Unstrapped < w.Unstrapped) Add("sfx.station.roof.strap");

            if (s.Music != w.Music)
            {
                if (s.Music == 1) Add("sfx.station.entertainer.mode_radio");
                else if (s.Music == 2) Add("sfx.station.entertainer.mode_karaoke");
                else if (s.Music == 3) Add("sfx.station.entertainer.mode_pa");
                else if (w.Music != 3) Add("sfx.station.entertainer.mode_off");      // a finished PA announcement is not somebody switching off
            }
            if (s.Stamps <= 0 && w.Stamps > 0) Add("sfx.station.supervisor.stamps_out");
            if ((s.CrewedStations & ~w.Crewed) != 0) Add("sfx.station.crew.take_station");
            if (s.NextStop >= 0 && s.NextStop != w.NextStop) Add("sfx.station.navigator.callout");

            if (s.Stars > 0 && w.Stars == 0 && !s.Failed)       // 1..5 stars, three sounds
                Add(s.Stars >= 5 ? "sfx.level.stars_3" : s.Stars >= 3 ? "sfx.level.stars_2" : "sfx.level.stars_1");
            if (s.Promoted && !w.Promoted) Add("sfx.level.promoted");
        }

        void Passengers(CueSnapshot s, bool live, List<ActionCue> into)
        {
            _seen.Clear();
            bool sat = false, stood = false, boarded = false, upset = false, left = false;      // one of each sound per read
            int knocked = live && s.BagKnocks > _was.BagKnocks ? s.LastKnockId : int.MinValue;
            foreach (var p in s.Passengers)
            {
                _seen[p.Id] = p;
                if (!live) continue;
                bool known = _riders.TryGetValue(p.Id, out var was);
                if (p.Id == knocked) { into.Add(new ActionCue("sfx.passenger.knocked", p.Id)); Bark(p, into); }
                if (!p.Aboard) continue;
                if (!known || !was.Aboard)
                {
                    // new aboard, whether seen waiting before or not (the shift takes a whole queue off the stop before they step in)
                    if (!boarded) { boarded = true; into.Add(new ActionCue("sfx.passenger.board", p.Id)); Bark(p, into); }
                    continue;
                }
                if (was.State == p.State) continue;
                if (p.State == Seated && !sat) { sat = true; into.Add(new ActionCue("sfx.passenger.sit", p.Id)); }
                else if (p.State == Standing && !stood) { stood = true; into.Add(new ActionCue("sfx.passenger.stand", p.Id)); }
                else if (p.State == Agitated && !upset) { upset = true; into.Add(new ActionCue("sfx.passenger.agitated", p.Id)); Bark(p, into); }
            }
            if (live)
                foreach (var pair in _riders)
                {
                    if (left || !pair.Value.Aboard) continue;
                    if (!_seen.TryGetValue(pair.Key, out var now) || now.State == Alighted && pair.Value.State != Alighted)
                    { left = true; into.Add(new ActionCue("sfx.passenger.alight", pair.Key)); }
                }
            var swap = _riders; _riders = _seen; _seen = swap;
        }

        void Bark(CuePassenger p, List<ActionCue> into)
        {
            if (_barkWait > 0f || p.Archetype == null) return;
            _barkWait = BarkGapSeconds;
            into.Add(new ActionCue(AudioActionIds.Bark(p.Archetype), p.Id));
        }
    }
}
