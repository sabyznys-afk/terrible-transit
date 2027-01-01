using System.Collections.Generic;

namespace TerribleTransit.Jobs.Road
{
    /// <summary>
    /// Roadside breakdown: secure the bus (Option keys, in order), set the warning triangle's distance
    /// (Left/Right, Use), inspect parts (Up/Down, Use), then Option1 repair or Option2 call the mechanic.
    /// </summary>
    public sealed class BreakdownJob : RoadJob
    {
        static readonly string[] Parts = { "tyre", "coolant", "battery", "fuse", "air", "belt" };
        static readonly string[] Symptoms = { "pulls", "heat", "dead", "doors", "doors", "heat" };
        static readonly bool[] Fixable = { false, true, true, true, false, false };
        /// <summary>Parking brake, hazard lights, high-visibility vest.</summary>
        internal static readonly JobInput[] Secure = { JobInput.Option3, JobInput.Option1, JobInput.Option2 };
        static readonly string[] Secured = { "brake", "hazards", "vest" };
        internal const int FarthestTriangle = 150;
        internal const float InspectSeconds = 2f;

        int _fault, _secured, _distance, _cursor, _need;
        bool _placed;
        float _busy;
        readonly bool[] _seen = new bool[6];
        string _note, _conditions;

        public override string Id => "breakdown";
        public override JobGroup Group => JobGroup.Road;
        protected override string Blocked(in JobWorld world) => world.AtDepot ? K("no.depot") : null;

        internal int Fault => _fault;
        internal static bool CanFix(int part) => Fixable[part];
        internal int Distance => _distance;
        internal int MinDistance => _need;
        internal int Cursor => _cursor;

        protected override void Reset(in JobWorld world)
        {
            _fault = Random.Next(Parts.Length); _secured = 0; _distance = 10; _cursor = 0; _placed = false; _busy = 0f; _note = null;
            _need = world.Night || world.Raining ? 100 : 50;
            _conditions = world.Night ? "night" : world.Raining ? "rain" : "day";
            for (int i = 0; i < _seen.Length; i++) _seen[i] = false;
            InstructionKey = K("secure");
        }

        protected override void Advance(float seconds, in JobWorld world)
        {
            if (_busy <= 0f || (_busy -= seconds) > 0f) return;
            _seen[_cursor] = true;
            Cue(_cursor == _fault ? JobCue.Good : JobCue.Select);
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            if (_secured < Secure.Length)
            {
                if (input < JobInput.Option1) return;
                if (input != Secure[_secured]) { Sum.Satisfaction -= 2f; _note = K("unsafe"); Mistake(); return; }
                _secured++; _note = null; Cue(JobCue.Good);
                Progress = _secured * 0.1f;
                if (_secured == Secure.Length) InstructionKey = K("triangle");
            }
            else if (!_placed) Triangle(input);
            else if (_busy <= 0f) Diagnose(input);
        }

        void Triangle(JobInput input)
        {
            if (input == JobInput.Left || input == JobInput.Right)
            {
                _distance = System.Math.Max(10, System.Math.Min(200, _distance + (input == JobInput.Right ? 10 : -10)));
                Cue(JobCue.Select);
            }
            if (input != JobInput.Use) return;
            if (_distance < _need || _distance > FarthestTriangle)
            {
                Sum.Satisfaction -= 1f; _note = K(_distance < _need ? "tooclose" : "toofar"); Mistake();
                return;
            }
            _placed = true; _note = null; Progress = 0.5f; InstructionKey = K("find"); Cue(JobCue.Good);
        }

        void Diagnose(JobInput input)
        {
            switch (input)
            {
                case JobInput.Up: _cursor = Wrap(_cursor - 1, Parts.Length); Cue(JobCue.Select); break;
                case JobInput.Down: _cursor = Wrap(_cursor + 1, Parts.Length); Cue(JobCue.Select); break;
                case JobInput.Use: _busy = InspectSeconds; _note = null; Cue(JobCue.Work); break;
                case JobInput.Option1:
                    if (!_seen[_cursor]) { _note = K("uninspected"); Cue(JobCue.Bad); }
                    else if (_cursor != _fault) { Sum.Cash -= 10; Sum.Condition -= 0.05f; Sum.DelaySeconds += 120f; _note = K("notit"); Mistake(); }
                    else if (!Fixable[_fault]) { _note = K("mechanic"); Cue(JobCue.Bad); }
                    else { Sum.Cash -= 10; Sum.Condition -= 0.02f; Sum.DelaySeconds += Elapsed + 120f; Finish(true, Sum); }
                    break;
                case JobInput.Option2:
                    bool known = _seen[_fault];
                    Sum.Cash -= known ? 60 : 120;
                    Sum.DelaySeconds += Elapsed + (!known ? 1800f : Fixable[_fault] ? 900f : 600f);
                    Finish(known, Sum);
                    break;
            }
        }

        protected override void Write(List<JobLine> lines)
        {
            lines.Add(Line(K("symptom." + Symptoms[_fault])));
            lines.Add(Line(K("conditions." + _conditions)));
            if (_secured < Secure.Length)
            {
                for (int i = 0; i < _secured; i++) lines.Add(Line(K("done." + Secured[i])));
                lines.Add(Line(K("opt.hazards")));
                lines.Add(Line(K("opt.vest")));
                lines.Add(Line(K("opt.brake")));
                lines.Add(Line(K("opt.engine")));
            }
            else if (!_placed) lines.Add(Choice(K("distance"), true, _distance.ToString()));
            else
            {
                for (int i = 0; i < Parts.Length; i++)
                    lines.Add(Choice(K("part." + Parts[i]), i == _cursor, _seen[i] ? K("read." + Parts[i] + (i == _fault ? ".bad" : ".ok")) : K("unchecked")));
                if (_busy > 0f) lines.Add(Line(K("inspecting")));
                lines.Add(Line(K("opt.repair")));
                lines.Add(Line(K("opt.call")));
            }
            if (_note != null) lines.Add(Line(_note));
        }
    }
}
