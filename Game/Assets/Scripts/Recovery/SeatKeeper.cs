using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Recovery
{
    /// <summary>
    /// Host: who gets which station back. A lost link or a silent client leaves its station to Clunky Auto; coming back, they get
    /// it again if nobody else has taken it. A client is silent when the controls it sends thirty times a second stop arriving,
    /// long before the transport gives the link up.
    /// </summary>
    public sealed class SeatKeeper
    {
        public const float SilenceSeconds = 1.5f;       // PROVISIONAL
        /// <summary>One step never counts for more, so the host's own hitch does not make everybody silent.</summary>
        public const float MaxStep = 0.1f;

        readonly Dictionary<ulong, StationId> _kept = new Dictionary<ulong, StationId>();
        readonly Dictionary<ulong, float> _age = new Dictionary<ulong, float>();        // of those who have been heard and are not silent yet
        readonly HashSet<ulong> _silent = new HashSet<ulong>();
        readonly List<ulong> _keys = new List<ulong>();

        /// <summary>Their controls arrived. True when they had been silent: give their station back.</summary>
        public bool Heard(PlayerId player) { _age[player.Value] = 0f; return _silent.Remove(player.Value); }

        /// <summary>Advance the clocks; those who just went silent are added to <paramref name="wentSilent"/>.</summary>
        public void Tick(float dt, List<PlayerId> wentSilent)
        {
            dt = Math.Max(0f, Math.Min(MaxStep, dt));
            _keys.Clear(); _keys.AddRange(_age.Keys);
            foreach (var key in _keys)
            {
                float age = _age[key] + dt;
                if (age < SilenceSeconds) { _age[key] = age; continue; }
                _age.Remove(key); _silent.Add(key); wentSilent.Add(new PlayerId(key));
            }
        }

        /// <summary>Remember the station they are losing.</summary>
        public void Keep(PlayerId player, StationId station) => _kept[player.Value] = station;

        /// <summary>They left. After a lost link the station stays theirs to come back to; anyone who chose to go gives it up.</summary>
        public void Left(PlayerId player, LeaveReason why, StationId? held)
        {
            _age.Remove(player.Value); _silent.Remove(player.Value);
            if (why != LeaveReason.Timeout && why != LeaveReason.TransportError) _kept.Remove(player.Value);
            else if (held.HasValue) _kept[player.Value] = held.Value;
        }

        /// <summary>The station to give back, once.</summary>
        public bool TryTakeBack(PlayerId player, out StationId station)
        {
            if (!_kept.TryGetValue(player.Value, out station)) return false;
            _kept.Remove(player.Value);
            return true;
        }
    }
}
