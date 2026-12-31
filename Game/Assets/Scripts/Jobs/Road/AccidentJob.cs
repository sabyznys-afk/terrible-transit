using System.Collections.Generic;

namespace TerribleTransit.Jobs.Road
{
    /// <summary>
    /// Accident report: gather evidence (Option1 photos, Option2 witness, Option3 tachograph), fill the form
    /// (Up/Down field, Left/Right value) and send it with Use on the last line. An untrue form costs.
    /// </summary>
    public sealed class AccidentJob : RoadJob
    {
        static readonly string[] Fields = { "kind", "fault", "light", "weather", "injured", "speed" };
        static readonly string[][] Values =
        {
            new[] { "rear", "reverse", "cyclist", "redlight", "cutin" }, new[] { "us", "them" }, new[] { "day", "night" },
            new[] { "dry", "rain" }, new[] { "no", "yes" }, new[] { "0", "10", "30", "50" }
        };
        const int Kind = 0, Fault = 1, Light = 2, Weather = 3, Injured = 4, Speed = 5;
        /// <summary>Per kind: fault, injured, speed.</summary>
        static readonly int[][] Facts = { new[] { 1, 0, 0 }, new[] { 0, 0, 1 }, new[] { 0, 1, 1 }, new[] { 1, 0, 2 }, new[] { 1, 1, 2 } };

        readonly int[] _truth = new int[6], _form = new int[6];
        int _row;
        bool _photos, _witness, _tacho;
        string _note;

        public override string Id => "accident";
        public override JobGroup Group => JobGroup.Road;

        internal int Truth(int field) => _truth[field];
        internal int Form(int field) => _form[field];
        internal static int FieldCount => Fields.Length;

        protected override void Reset(in JobWorld world)
        {
            int kind = Random.Next(Facts.Length);
            _truth[Kind] = kind; _truth[Fault] = Facts[kind][0]; _truth[Injured] = Facts[kind][1]; _truth[Speed] = Facts[kind][2];
            _truth[Light] = world.Night ? 1 : 0; _truth[Weather] = world.Raining ? 1 : 0;
            for (int i = 0; i < _form.Length; i++) _form[i] = -1;
            _row = 0; _photos = _witness = _tacho = false; _note = null;
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            int rows = Fields.Length + 1;
            switch (input)
            {
                case JobInput.Option1: _photos = true; Cue(JobCue.Work); break;
                case JobInput.Option2: _witness = true; Cue(JobCue.Work); break;
                case JobInput.Option3: _tacho = true; Cue(JobCue.Work); break;
                case JobInput.Up: _row = Wrap(_row - 1, rows); Cue(JobCue.Select); break;
                case JobInput.Down: _row = Wrap(_row + 1, rows); Cue(JobCue.Select); break;
                case JobInput.Left: case JobInput.Right:
                    if (_row >= Fields.Length) break;
                    int step = input == JobInput.Right ? 1 : -1;
                    _form[_row] = _form[_row] < 0 ? (step > 0 ? 0 : Values[_row].Length - 1) : Wrap(_form[_row] + step, Values[_row].Length);
                    _note = null; Cue(JobCue.Select);
                    Progress = Filled() / (float)rows;
                    break;
                case JobInput.Use:
                    if (_row < Fields.Length) break;
                    if (Filled() < Fields.Length) { _note = K("incomplete"); Cue(JobCue.Bad); }
                    else Send();
                    break;
            }
        }

        int Filled()
        {
            int n = 0;
            foreach (var v in _form) if (v >= 0) n++;
            return n;
        }

        void Send()
        {
            int wrong = 0;
            for (int i = 0; i < _form.Length; i++) if (_form[i] != _truth[i]) wrong++;
            bool ourFault = _truth[Fault] == 0, claimedOurs = _form[Fault] == 0;
            var result = new JobOutcome { DelaySeconds = Elapsed + 120f };
            if (ourFault && !claimedOurs) { result.Cash = -150; result.Satisfaction = -8f; }
            else if (!ourFault && claimedOurs) result.Cash = -80;
            else result.Cash = (ourFault ? -30 : 60) - 10 * wrong;
            Finish(ourFault == claimedOurs && wrong <= 1, result);
        }

        string Value(int field, int value) => field == Speed ? Values[field][value] : K(Fields[field] + "." + Values[field][value]);

        protected override void Write(List<JobLine> lines)
        {
            if (_photos) lines.Add(Line(K("photo." + Values[Kind][_truth[Kind]])));
            if (_witness)
            {
                lines.Add(Line(K("witness." + Values[Kind][_truth[Kind]])));
                lines.Add(Line(K(_truth[Injured] == 1 ? "witness.hurt" : "witness.unhurt")));
            }
            if (_tacho) lines.Add(Line(K("tacho"), Values[Speed][_truth[Speed]]));
            lines.Add(Line(K("opt.photos")));
            lines.Add(Line(K("opt.witness")));
            lines.Add(Line(K("opt.tacho")));
            for (int i = 0; i < Fields.Length; i++)
                lines.Add(Choice(K("field." + Fields[i]), i == _row, _form[i] < 0 ? K("unset") : Value(i, _form[i])));
            lines.Add(Choice(K("send"), _row == Fields.Length));
            if (_note != null) lines.Add(Line(_note));
        }
    }
}
