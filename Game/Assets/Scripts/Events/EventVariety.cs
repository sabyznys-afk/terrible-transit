using System.Collections.Generic;

namespace TerribleTransit.Events
{
    /// <summary>
    /// What this shift has had lately, so it does not play the same thing again: nothing among the last few, and no
    /// "this then that" pair a second time. Depends only on what has started, so the stream stays repeatable.
    /// </summary>
    public sealed class EventVariety
    {
        readonly int _memory;
        readonly Queue<string> _recent = new Queue<string>();
        readonly HashSet<string> _pairs = new HashSet<string>();
        public string Last { get; private set; }

        public EventVariety(int memory) { _memory = memory; }

        public bool Allows(string id) => !_recent.Contains(id) && (Last == null || !_pairs.Contains(Last + ">" + id));

        public void Note(string id)
        {
            if (Last != null) _pairs.Add(Last + ">" + id);
            Last = id;
            _recent.Enqueue(id);
            while (_recent.Count > _memory) _recent.Dequeue();
        }

        public void Clear() { _recent.Clear(); _pairs.Clear(); Last = null; }
    }
}
