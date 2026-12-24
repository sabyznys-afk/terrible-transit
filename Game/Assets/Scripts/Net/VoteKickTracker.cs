using System;
using System.Collections.Generic;
using TerribleTransit.Contracts;

namespace TerribleTransit.Net
{
    /// <summary>A12: open votes to remove a player. One vote per voter and target; a vote runs out after VoteSeconds.</summary>
    public sealed class VoteKickTracker
    {
        public const double VoteSeconds = 30;
        /// <summary>More than half of everybody but the target, and never one person alone.</summary>
        public static int Needed(int eligible) => Math.Max(2, eligible / 2 + 1);

        readonly Dictionary<(ulong Target, ulong Voter), double> _until = new Dictionary<(ulong, ulong), double>();

        /// <summary>Count this vote; returns how many are standing against the target now.</summary>
        public int Vote(PlayerId voter, PlayerId target, double now)
        {
            Drop(kv => kv.Value <= now);
            _until[(target.Value, voter.Value)] = now + VoteSeconds;
            int n = 0; foreach (var k in _until.Keys) if (k.Target == target.Value) n++;
            return n;
        }

        /// <summary>Somebody left: their votes and the votes against them go with them.</summary>
        public void Forget(PlayerId player) => Drop(kv => kv.Key.Target == player.Value || kv.Key.Voter == player.Value);

        public void Clear() => _until.Clear();

        void Drop(Func<KeyValuePair<(ulong Target, ulong Voter), double>, bool> gone)
        {
            var dead = new List<(ulong, ulong)>(); foreach (var kv in _until) if (gone(kv)) dead.Add(kv.Key);
            foreach (var k in dead) _until.Remove(k);
        }
    }
}
