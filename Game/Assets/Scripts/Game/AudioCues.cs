using System.Collections.Generic;
using TerribleTransit.Passengers;
using TerribleTransit.Stations;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Turns what a screen already knows (the <see cref="ShiftView"/>) into sound events by watching what changed. The host and every
    /// client run the same detector over the same replicated view, so each machine hears each event once and nothing about sound
    /// travels over the network. The first view after a start or restart only sets the baseline and makes no sound.
    /// </summary>
    public sealed class AudioCues
    {
        public const float BumpLurch = 4f, BrakeLurch = 2.5f, BrakeMinKph = 5f;

        bool _has, _fuse, _docked, _finished, _bump, _brake;
        DoorState _door; int _fares, _delivered, _missed, _angry, _roofLost, _rulings, _complaints, _loose, _tumbles, _bagThrows, _roadWarnings, _roadHits;

        readonly HashSet<int> _thanked = new HashSet<int>();    // riders already thanked for, so each one chimes once

        public void Reset() { _has = false; }

        /// <summary>True when somebody is newly thankful; the set follows the view.</summary>
        bool NewThanks(ShiftView v)
        {
            bool fresh = false;
            foreach (var p in v.Passengers)
                if (p.Need == NeedKind.Thanks) { if (_thanked.Add(p.Id)) fresh = true; }
                else _thanked.Remove(p.Id);
            return fresh;
        }

        public void Read(ShiftView v, List<GameSound> into)
        {
            int rulings = v.Upheld + v.Overruled;
            bool bump = System.Math.Abs(v.Lurch) > BumpLurch, brake = v.Lurch < -BrakeLurch && v.SpeedKph > BrakeMinKph;
            // a counter that went down means a new shift: start again silently
            if (!_has || v.Delivered < _delivered || v.Missed < _missed || v.Fares < _fares || v.LeftAngry < _angry || rulings < _rulings
                || v.Tumbles < _tumbles || v.BagThrows < _bagThrows || v.RoadWarnings < _roadWarnings || v.RoadHits < _roadHits) { _thanked.Clear(); NewThanks(v); Remember(v, rulings, bump, brake); return; }

            if (v.Door != _door)
            {
                if (v.Door == DoorState.Opening) into.Add(GameSound.DoorOpen);
                else if (v.Door == DoorState.Closing || v.Door == DoorState.Closed && _door == DoorState.Open) into.Add(GameSound.DoorClose);
            }
            if (v.Delivered > _delivered || v.Fares > _fares) into.Add(GameSound.Fare);
            if (v.LeftAngry > _angry) into.Add(GameSound.Angry);
            if (v.Missed > _missed) into.Add(GameSound.Missed);
            if (v.FuseBlown && !_fuse) into.Add(GameSound.Fuse);
            if ((bump && !_bump) || v.RoofLost > _roofLost) into.Add(GameSound.Bump);
            if (brake && !_brake) into.Add(GameSound.BrakeHiss);
            if (v.Complaints > _complaints || v.Unstrapped > _loose) into.Add(GameSound.Warning);
            if (v.Docked && !_docked) into.Add(GameSound.StopChime);
            if (rulings > _rulings) into.Add(GameSound.Stamp);
            if (v.Finished && !_finished) into.Add(GameSound.RouteEnd);
            // appended sounds: each fires once per read in which its counter rose (several rises in one frame are one sound, not a burst)
            if (v.Tumbles > _tumbles) into.Add(GameSound.Thud);
            if (v.RoadWarnings > _roadWarnings) into.Add(GameSound.RoadWarn);
            if (v.RoadHits > _roadHits) into.Add(GameSound.RoadHit);
            if (v.BagThrows > _bagThrows) into.Add(GameSound.BagWhoosh);
            if (NewThanks(v)) into.Add(GameSound.Thanks);
            Remember(v, rulings, bump, brake);
        }

        void Remember(ShiftView v, int rulings, bool bump, bool brake)
        {
            _has = true; _door = v.Door; _fares = v.Fares; _delivered = v.Delivered; _missed = v.Missed; _angry = v.LeftAngry; _roofLost = v.RoofLost;
            _rulings = rulings; _fuse = v.FuseBlown; _docked = v.Docked; _finished = v.Finished; _bump = bump; _brake = brake; _complaints = v.Complaints; _loose = v.Unstrapped;
            _tumbles = v.Tumbles; _bagThrows = v.BagThrows; _roadWarnings = v.RoadWarnings; _roadHits = v.RoadHits;
        }
    }

    /// <summary>One footstep for every <see cref="Interval"/> seconds a body spends walking.</summary>
    public sealed class FootstepCues
    {
        public const float Interval = 0.45f;
        readonly Dictionary<ulong, float> _time = new Dictionary<ulong, float>();
        readonly List<ulong> _gone = new List<ulong>();

        public void Reset() { _time.Clear(); }

        /// <summary>Players whose foot came down during dt.</summary>
        public void Read(ShiftView v, float dt, List<ulong> into)
        {
            foreach (var c in v.Crew)
            {
                if (!c.Moving) { _time[c.Player] = Interval * 0.5f; continue; }
                _time.TryGetValue(c.Player, out float t); t += dt;
                if (t >= Interval) { t -= Interval; into.Add(c.Player); }
                _time[c.Player] = t;
            }
            _gone.Clear();
            foreach (var key in _time.Keys) { bool here = false; foreach (var c in v.Crew) if (c.Player == key) { here = true; break; } if (!here) _gone.Add(key); }
            foreach (var key in _gone) _time.Remove(key);
        }
    }
}
