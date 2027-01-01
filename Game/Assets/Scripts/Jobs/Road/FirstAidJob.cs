using System;
using System.Collections.Generic;

namespace TerribleTransit.Jobs.Road
{
    /// <summary>
    /// Emergency help: Option1-3 check the passenger, Up/Down and Use give aid in the right order.
    /// Chest compressions are a rhythm: press Use about 110 times a minute.
    /// </summary>
    public sealed class FirstAidJob : RoadJob
    {
        internal enum Aid { Ambulance, Recovery, Legs, Air, Sugar, Water, Pressure, BackBlows, Thrusts, Cpr }
        static readonly string[] Cases = { "faint", "sugar", "arrest", "choking", "bleeding", "unconscious" };
        static readonly string[] Response = { "drowsy", "drowsy", "none", "awake", "awake", "none" };
        static readonly string[] Breathing = { "normal", "normal", "none", "blocked", "fast", "normal" };
        static readonly float[] Drain = { 0.3f, 0.5f, 1.2f, 1.2f, 0.8f, 0.6f };
        static readonly Aid[][] Plans =
        {
            new[] { Aid.Legs, Aid.Air }, new[] { Aid.Sugar }, new[] { Aid.Ambulance, Aid.Cpr },
            new[] { Aid.BackBlows, Aid.Thrusts }, new[] { Aid.Pressure, Aid.Ambulance }, new[] { Aid.Ambulance, Aid.Recovery }
        };
        internal const int Beats = 20;
        internal const float FastestBeat = 0.45f, SlowestBeat = 0.65f;
        const int AidCount = 10;

        int _case, _step, _cursor, _beats;
        float _vitals, _lastPress;
        bool _response, _breathing, _asked, _called, _cpr;
        string _note;

        public override string Id => "firstaid";
        public override JobGroup Group => JobGroup.Passengers;

        internal Aid Next => Plans[_case][_step];
        internal int Cursor => _cursor;
        internal bool Compressing => _cpr;
        internal int Case => _case;

        protected override void Reset(in JobWorld world)
        {
            _case = Random.Next(Cases.Length); _step = 0; _cursor = 0; _beats = 0; _vitals = 100f;
            _response = _breathing = _asked = _called = _cpr = false; _note = null;
        }

        protected override void Advance(float seconds, in JobWorld world)
        {
            bool pumping = _cpr && _beats > 0 && Elapsed - _lastPress < 1f;
            if (!pumping) _vitals -= Drain[_case] * seconds;
            if (_vitals <= 0f) Finish(false, new JobOutcome { Satisfaction = -25f, DelaySeconds = 900f });
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            if (_cpr)
            {
                if (input == JobInput.Use) Compress();
                return;
            }
            switch (input)
            {
                case JobInput.Option1: _response = true; Cue(JobCue.Select); break;
                case JobInput.Option2: _breathing = true; Cue(JobCue.Select); break;
                case JobInput.Option3: _asked = true; Cue(JobCue.Select); break;
                case JobInput.Up: _cursor = Wrap(_cursor - 1, AidCount); Cue(JobCue.Select); break;
                case JobInput.Down: _cursor = Wrap(_cursor + 1, AidCount); Cue(JobCue.Select); break;
                case JobInput.Use: Give((Aid)_cursor); break;
            }
        }

        void Give(Aid aid)
        {
            if (aid == Next)
            {
                if (aid == Aid.Ambulance) _called = true;
                if (aid == Aid.Cpr) { _cpr = true; _beats = 0; _note = null; InstructionKey = K("cpr"); Cue(JobCue.Work); return; }
                StepDone();
            }
            else if (aid == Aid.Ambulance) { _called = true; _note = K("called"); Cue(JobCue.Select); }
            else { _vitals -= 15f; _note = K("wrong"); Mistake(); }
        }

        void Compress()
        {
            float gap = Elapsed - _lastPress;
            _lastPress = Elapsed;
            if (_beats > 0 && (gap < FastestBeat || gap > SlowestBeat))
            {
                _note = K(gap < FastestBeat ? "fast" : "slow");
                Cue(JobCue.Bad);
                return;
            }
            _beats++; _note = K("good"); Cue(JobCue.Work);
            if (_beats >= Beats) { _cpr = false; StepDone(); }
        }

        void StepDone()
        {
            _note = K("right"); Cue(JobCue.Good);
            do _step++;
            while (_step < Plans[_case].Length && _called && Plans[_case][_step] == Aid.Ambulance);
            Progress = _step / (float)Plans[_case].Length;
            if (_step >= Plans[_case].Length)
                Finish(true, new JobOutcome { Satisfaction = 12f, DelaySeconds = Elapsed + (_called ? 300f : 60f) });
        }

        protected override void Write(List<JobLine> lines)
        {
            lines.Add(Line(K("vitals"), ((int)Math.Max(0f, _vitals)).ToString()));
            if (_response) lines.Add(Line(K("response." + Response[_case])));
            if (_breathing) lines.Add(Line(K("breathing." + Breathing[_case])));
            if (_asked) lines.Add(Line(K("clue." + Cases[_case])));
            if (_note != null) lines.Add(Line(_note));
            if (_cpr)
            {
                lines.Add(Line(K("beats"), _beats.ToString(), Beats.ToString()));
                return;
            }
            lines.Add(Line(K("opt.response")));
            lines.Add(Line(K("opt.breathing")));
            lines.Add(Line(K("opt.ask")));
            for (int i = 0; i < AidCount; i++) lines.Add(Choice(K("aid." + ((Aid)i).ToString().ToLowerInvariant()), i == _cursor));
        }
    }
}
