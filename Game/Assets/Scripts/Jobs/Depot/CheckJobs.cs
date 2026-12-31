using System;
using System.Collections.Generic;

namespace TerribleTransit.Jobs.Depot
{
    /// <summary>
    /// Pre-departure inspection: six points. Use takes the reading, Option1 passes it, Option2 writes it up as a defect,
    /// Option3 signs the sheet. The limit is printed with the reading; worn systems of the real bus read as defects.
    /// </summary>
    public sealed class InspectionJob : DepotJob, IRepairsBus
    {
        public const int Points = 6;
        // tenths (lamps: whole): good from/to, bad from/to
        static readonly int[,] Range = { { 16, 32, 8, 14 }, { 17, 60, 8, 15 }, { 71, 90, 55, 69 }, { 25, 39, 41, 60 }, { 0, 0, 1, 3 }, { 101, 140, 60, 99 } };
        internal readonly bool[] Defect = new bool[Points];
        internal readonly int[] Reading = new int[Points];
        /// <summary>0 not judged, 1 passed, 2 written up.</summary>
        internal readonly int[] Verdict = new int[Points];
        readonly bool[] _read = new bool[Points];
        int _at;

        public override string Id => "inspection";
        public int RepairMask { get; private set; }

        protected override void Setup(in JobWorld world)
        {
            bool any = false;
            for (int i = 0; i < Points; i++)
            {
                Defect[i] = i < 5 && Report.WearOf(i) >= FaultAt || Random.Next(8) == 0;
                any |= Defect[i];
                _read[i] = false; Verdict[i] = 0;
            }
            if (!any) Defect[Random.Next(Points)] = true;
            for (int i = 0; i < Points; i++)
            {
                int side = Defect[i] ? 2 : 0;
                Reading[i] = Random.Next(Range[i, side], Range[i, side + 1] + 1);
            }
            _at = 0; RepairMask = 0;
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            switch (input)
            {
                case JobInput.Up: case JobInput.Left: _at = Wrap(_at - 1, Points); Cue(JobCue.Select); break;
                case JobInput.Down: case JobInput.Right: _at = Wrap(_at + 1, Points); Cue(JobCue.Select); break;
                case JobInput.Use: _read[_at] = true; Cue(JobCue.Work); break;
                case JobInput.Option1: case JobInput.Option2:
                    if (!_read[_at]) Bad("look_first");
                    else { Verdict[_at] = input == JobInput.Option1 ? 1 : 2; Cue(JobCue.Select); }
                    break;
                case JobInput.Option3: Sign(); break;
            }
            int n = 0;
            foreach (int v in Verdict) if (v != 0) n++;
            if (State == JobState.Active) Progress = n / (float)Points;
        }

        void Sign()
        {
            int missed = 0, falseAlarm = 0, found = 0, mask = 0;
            for (int i = 0; i < Points; i++)
            {
                if (Verdict[i] == 0) { Bad("unfinished"); return; }
                if (Defect[i] && Verdict[i] == 1) missed++;
                if (!Defect[i] && Verdict[i] == 2) falseAlarm++;
                if (Defect[i] && Verdict[i] == 2) { found++; if (i < 5) mask |= 1 << i; }
            }
            RepairMask = mask;
            Finish(missed == 0, new JobOutcome
            {
                Cash = -20 * found - 15 * falseAlarm, Satisfaction = missed == 0 ? 3f : -4f * missed,
                Condition = missed == 0 ? 0.1f : -0.05f * missed, DelaySeconds = Elapsed + 30 * found + 60 * falseAlarm
            });
        }

        protected override void Write(List<JobLine> lines)
        {
            for (int i = 0; i < Points; i++) lines.Add(Pick(K("row"), i == _at, K("part." + i), K("verdict." + Verdict[i])));
            lines.Add(_read[_at] ? Line(K("read." + _at), _at == 4 ? N(Reading[_at]) : Tenths(Reading[_at])) : Line(K("unread")));
            lines.Add(Line(K("tools")));
        }
    }

    /// <summary>
    /// Tyres: four wheels. Left/Right choose, Option1 pressure gauge, Option2 tread gauge, Up/Down add or release air,
    /// Option3 fits a new tyre (costly), Use signs off. Pressures 8.3 to 8.7 bar, tread at least 1.6 mm.
    /// </summary>
    public sealed class TyreJob : DepotJob, IRepairsBus
    {
        public const int LowOk = 83, HighOk = 87, LeastTread = 16;
        /// <summary>Tenths of a bar and of a millimetre.</summary>
        internal readonly int[] Pressure = new int[4], Tread = new int[4];
        readonly bool[] _gauged = new bool[4], _measured = new bool[4];
        int _at, _new, _wasted;

        public override string Id => "tyres";
        public int RepairMask { get; private set; }

        protected override void Setup(in JobWorld world)
        {
            for (int i = 0; i < 4; i++)
            {
                Pressure[i] = Random.Next(72, 93); Tread[i] = Random.Next(18, 80);
                _gauged[i] = _measured[i] = false;
            }
            Tread[Random.Next(4)] = Report.WearOf(1) >= FaultAt || Random.Next(2) == 0 ? Random.Next(8, LeastTread) : Random.Next(16, 22);
            int soft = Random.Next(4);
            Pressure[soft] = Random.Next(70, 80);
            _at = _new = _wasted = 0; RepairMask = 0;
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            switch (input)
            {
                case JobInput.Left: _at = Wrap(_at - 1, 4); Cue(JobCue.Select); break;
                case JobInput.Right: _at = Wrap(_at + 1, 4); Cue(JobCue.Select); break;
                case JobInput.Option1: _gauged[_at] = true; Cue(JobCue.Work); break;
                case JobInput.Option2: _measured[_at] = true; Cue(JobCue.Work); break;
                case JobInput.Up:
                    Pressure[_at] += 2; Cue(JobCue.Pour);
                    if (Pressure[_at] > 100) { Pressure[_at] = 90; Bad("too_much"); }
                    break;
                case JobInput.Down: Pressure[_at] = Math.Max(0, Pressure[_at] - 2); Cue(JobCue.Pour); break;
                case JobInput.Option3:
                    if (Tread[_at] >= LeastTread) { _wasted++; Bad("was_good"); } else Good("fitted", JobCue.Work);
                    _new++; Tread[_at] = 120; Pressure[_at] = Random.Next(78, 93); _gauged[_at] = false; _measured[_at] = true;
                    break;
                case JobInput.Use: SignOff(); break;
            }
            if (State != JobState.Active) return;
            int n = 0;
            for (int i = 0; i < 4; i++) { if (_gauged[i]) n++; if (_measured[i]) n++; }
            Progress = n / 8f;
        }

        void SignOff()
        {
            int wrong = 0, bald = 0;
            for (int i = 0; i < 4; i++)
            {
                if (!_gauged[i] || !_measured[i]) { Bad("unchecked"); return; }
                if (Pressure[i] < LowOk || Pressure[i] > HighOk) wrong++;
                if (Tread[i] < LeastTread) bald++;
            }
            bool fine = wrong == 0 && bald == 0;
            RepairMask = fine ? 1 << 1 : 0;
            Finish(fine, new JobOutcome
            {
                Cash = -60 * _new, Satisfaction = fine ? 2f - _wasted : -5f,
                Condition = fine ? 0.1f : -0.03f * wrong - 0.08f * bald, DelaySeconds = Elapsed + 90 * _new
            });
        }

        protected override void Write(List<JobLine> lines)
        {
            for (int i = 0; i < 4; i++)
                lines.Add(Pick(K("row"), i == _at, K("wheel." + i), _gauged[i] ? Tenths(Pressure[i]) : "?", _measured[i] ? Tenths(Tread[i]) : "?"));
            lines.Add(Line(K("limits")));
            lines.Add(Line(K("tools")));
        }
    }

    /// <summary>
    /// Fluids: oil, coolant, washer fluid and AdBlue. Up/Down choose the filler, Left/Right the jug in your hand,
    /// Option1 checks the level, Use pours one measure, Option2 drains, Option3 closes up. The coolant cap stays shut
    /// while the engine is hot.
    /// </summary>
    public sealed class FluidsJob : DepotJob, IRepairsBus
    {
        public const int Low = 6, High = 9, Coolant = 1;
        public const float CoolSeconds = 20f;
        internal readonly int[] Level = new int[4];
        internal readonly bool[] Spoiled = new bool[4];
        readonly bool[] _checked = new bool[4];
        float _heat;
        int _at, _jug, _spoils, _burns;

        public override string Id => "fluids";
        public int RepairMask { get; private set; }
        internal float Heat => _heat;

        protected override void Setup(in JobWorld world)
        {
            for (int i = 0; i < 4; i++) { Level[i] = Random.Next(2, 9); Spoiled[i] = false; _checked[i] = false; }
            Level[Random.Next(4)] = Random.Next(1, 4);
            _heat = 1f; _at = _jug = _spoils = _burns = 0; RepairMask = 0;
        }

        protected override void Tick(float seconds, in JobWorld world)
        {
            base.Tick(seconds, world);
            _heat = Math.Max(0f, _heat - seconds / CoolSeconds);
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            switch (input)
            {
                case JobInput.Up: _at = Wrap(_at - 1, 4); Cue(JobCue.Select); return;
                case JobInput.Down: _at = Wrap(_at + 1, 4); Cue(JobCue.Select); return;
                case JobInput.Left: _jug = Wrap(_jug - 1, 4); Cue(JobCue.Select); return;
                case JobInput.Right: _jug = Wrap(_jug + 1, 4); Cue(JobCue.Select); return;
                case JobInput.Option3: Close(); return;
            }
            if (input != JobInput.Use && input != JobInput.Option1 && input != JobInput.Option2) return;
            if (_at == Coolant && _heat > 0.3f) { _burns++; Bad("hot"); return; }
            if (input == JobInput.Option1) { _checked[_at] = true; Cue(JobCue.Work); }
            else if (input == JobInput.Option2)
            {
                if (Spoiled[_at]) { Spoiled[_at] = false; Level[_at] = 0; Good("drained", JobCue.Pour); }
                else if (Level[_at] > 0) { Level[_at]--; Cue(JobCue.Pour); }
            }
            else
            {
                Level[_at] = Math.Min(10, Level[_at] + 1);
                if (_jug != _at) { if (!Spoiled[_at]) _spoils++; Spoiled[_at] = true; Bad("wrong_jug"); }
                else if (Level[_at] > High) Bad("overfull");
                else Cue(JobCue.Pour);
            }
            int n = 0;
            for (int i = 0; i < 4; i++) if (_checked[i] && !Spoiled[i] && Level[i] >= Low && Level[i] <= High) n++;
            Progress = n / 4f;
        }

        void Close()
        {
            int wrong = 0;
            for (int i = 0; i < 4; i++)
            {
                if (!_checked[i]) { Bad("unchecked"); return; }
                if (Spoiled[i] || Level[i] < Low || Level[i] > High) wrong++;
            }
            RepairMask = wrong == 0 ? 1 : 0;
            Finish(wrong == 0, new JobOutcome
            {
                Cash = -12 - 40 * _spoils, Satisfaction = -5f * _burns,
                Condition = wrong == 0 ? 0.08f : -0.05f * wrong, DelaySeconds = Elapsed
            });
        }

        protected override void Write(List<JobLine> lines)
        {
            lines.Add(Line(K(_heat > 0.3f ? "engine_hot" : "engine_cool")));
            for (int i = 0; i < 4; i++)
                lines.Add(Pick(K("row"), i == _at, K("name." + i), _checked[i] ? N(Level[i]) : "?", Spoiled[i] ? K("spoiled") : "-"));
            lines.Add(Line(K("jug"), K("name." + _jug)));
            lines.Add(Line(K("limits"), N(Low), N(High)));
            lines.Add(Line(K("tools")));
        }
    }
}
