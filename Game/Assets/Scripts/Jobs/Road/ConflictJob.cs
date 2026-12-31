using System;
using System.Collections.Generic;

namespace TerribleTransit.Jobs.Road
{
    /// <summary>
    /// Passenger conflict: read how the passenger behaves, pick a reply with Up/Down and Use.
    /// Tension creeps up while you hesitate.
    /// </summary>
    public sealed class ConflictJob : RoadJob
    {
        /// <summary>A mood's number is the reply that suits it.</summary>
        static readonly string[] Moods = { "angry", "confused", "stubborn", "abusive", "violent" };
        static readonly string[] Replies = { "listen", "explain", "compromise", "warn", "control", "side" };
        static readonly string[] Causes = { "seat", "music", "window", "dog", "pushchair" };
        const int Violent = 4, Control = 4, Side = 5;
        internal const float Calm = 15f;

        int _mood, _cause, _cursor;
        float _tension, _extra;
        string _note;

        public override string Id => "conflict";
        public override JobGroup Group => JobGroup.Passengers;

        internal int Mood => _mood;
        internal int Cursor => _cursor;

        protected override void Reset(in JobWorld world)
        {
            _mood = Random.Next(Violent); _cause = Random.Next(Causes.Length); _cursor = 0;
            _tension = 55f; _extra = 0f; _note = null;
        }

        protected override void Advance(float seconds, in JobWorld world)
        {
            _tension += seconds;
            Judge();
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            if (input == JobInput.Up || input == JobInput.Down)
            {
                _cursor = Wrap(_cursor + (input == JobInput.Down ? 1 : -1), Replies.Length);
                Cue(JobCue.Select);
            }
            if (input != JobInput.Use) return;
            if (_cursor == _mood)
            {
                Cue(JobCue.Good);
                if (_mood == Violent) { Finish(true, new JobOutcome { DelaySeconds = Elapsed + 300f }); return; }
                _tension -= 18f; _note = K("better");
            }
            else
            {
                if (_cursor == Control) _extra += 60f;
                _tension += _cursor == Side ? 25f : 15f; _note = K("worse");
                Mistake();
            }
            Judge();
            if (State != JobState.Active) return;
            _mood = _tension >= 75f ? Violent : (_mood + 1 + Random.Next(Violent - 1)) % Violent;
        }

        void Judge()
        {
            Progress = Math.Max(0f, Math.Min(1f, (100f - _tension) / (100f - Calm)));
            if (_tension <= Calm) Finish(true, new JobOutcome { Satisfaction = 8f, DelaySeconds = Elapsed + _extra });
            else if (_tension >= 100f) Finish(false, new JobOutcome { Satisfaction = -15f, DelaySeconds = Elapsed + _extra + 240f });
        }

        protected override void Write(List<JobLine> lines)
        {
            lines.Add(Line(K("cause." + Causes[_cause])));
            lines.Add(Line(K("mood." + Moods[_mood])));
            lines.Add(Line(K("tension"), ((int)Math.Min(100f, _tension)).ToString()));
            if (_note != null) lines.Add(Line(_note));
            for (int i = 0; i < Replies.Length; i++) lines.Add(Choice(K("reply." + Replies[i]), i == _cursor));
        }
    }
}
