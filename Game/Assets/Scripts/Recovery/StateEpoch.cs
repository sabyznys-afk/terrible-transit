using System;
using System.Runtime.CompilerServices;
using TerribleTransit.Contracts;

namespace TerribleTransit.Recovery
{
    /// <summary>
    /// A17: the state epoch of a session. The host starts a new one for every shift and every leg of a level, and every in-shift
    /// message carries it. What belongs to an earlier one (a late packet, a replay, the link of the previous shift) is dropped and counted.
    /// </summary>
    public sealed class StateEpoch
    {
        static readonly ConditionalWeakTable<ISessionService, StateEpoch> Sessions = new ConditionalWeakTable<ISessionService, StateEpoch>();

        /// <summary>One per session, however many shifts it plays.</summary>
        public static StateEpoch For(ISessionService session) => Sessions.GetValue(session, s => new StateEpoch(s));

        /// <summary>Host: the epoch in force. Client: the newest one heard of.</summary>
        public uint Current { get; private set; }
        /// <summary>Messages refused as stale or unstamped.</summary>
        public int Rejected { get; private set; }

        StateEpoch(ISessionService session)
        {
            session.StateChanged += (was, now) =>
            {
                if (now == SessionState.None) Current = 0;          // the next session starts its own count
                // back in the lobby: nothing of the shift that just ended counts any more (the host's next one is higher)
                else if (!session.IsHost && now == SessionState.Lobby && (was == SessionState.InShift || was == SessionState.Results)) Current++;
            };
        }

        /// <summary>Host: a new shift or a new leg.</summary>
        public void Advance() => Current++;

        /// <summary>Host: only the epoch in force. Client: that one or a newer one, which is then in force.</summary>
        public bool Accept(uint stamp, bool fromHost)
        {
            if (fromHost ? stamp >= Current : stamp == Current) { Current = stamp; return true; }
            Rejected++;
            return false;
        }

        public void Refuse() => Rejected++;
    }
}
