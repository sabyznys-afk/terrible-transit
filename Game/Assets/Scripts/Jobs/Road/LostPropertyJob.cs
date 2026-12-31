using System;
using System.Collections.Generic;

namespace TerribleTransit.Jobs.Road
{
    /// <summary>
    /// Lost property: walk the seats with the arrows, Use searches one, then decide what happens
    /// to each find. Option1 register it, Option2 call the owner, Option3 call the police, Option4 bin it.
    /// </summary>
    public sealed class LostPropertyJob : RoadJob
    {
        internal const int Rows = 5, Seats = 4, Items = 3;
        internal const float TimeLimit = 150f, SearchSeconds = 1.5f;
        static readonly string[] Names = { "phone", "wallet", "bag", "sandwich", "umbrella", "medicine" };
        static readonly int[] Answers = { 1, 0, 2, 3, 0, 1 };
        const int Bag = 2;

        readonly int[] _seat = new int[Rows * Seats];
        readonly bool[] _searched = new bool[Rows * Seats];
        int _row, _col, _holding, _done;
        float _busy;
        string _note;

        public override string Id => "lostproperty";
        public override JobGroup Group => JobGroup.Passengers;

        /// <summary>The item (or -1) still on a seat.</summary>
        internal int ItemAt(int row, int col) => _searched[row * Seats + col] ? -1 : _seat[row * Seats + col];
        internal int Holding => _holding;
        internal static JobInput Answer(int item) => JobInput.Option1 + Answers[item];

        protected override void Reset(in JobWorld world)
        {
            _row = 0; _col = 0; _holding = -1; _done = 0; _busy = 0f; _note = null;
            var items = new List<int> { 0, 1, 2, 3, 4, 5 };
            var places = new List<int>();
            for (int i = 0; i < _seat.Length; i++) { _seat[i] = -1; _searched[i] = false; places.Add(i); }
            Shuffle(items); Shuffle(places);
            for (int i = 0; i < Items; i++) _seat[places[i]] = items[i];
        }

        protected override void Advance(float seconds, in JobWorld world)
        {
            if (_busy > 0f && (_busy -= seconds) <= 0f) Searched();
            if (State == JobState.Active && Elapsed > TimeLimit) Finish(false, new JobOutcome { Satisfaction = -5f, DelaySeconds = Elapsed });
        }

        void Searched()
        {
            int at = _row * Seats + _col;
            _searched[at] = true;
            _holding = _seat[at];
            if (_holding >= 0) { _note = null; InstructionKey = K("decide"); Cue(JobCue.Good); return; }
            int nearest = int.MaxValue;
            for (int i = 0; i < _seat.Length; i++)
                if (_seat[i] >= 0 && !_searched[i]) nearest = Math.Min(nearest, Math.Abs(i / Seats - _row) + Math.Abs(i % Seats - _col));
            _note = K(nearest <= 1 ? "warm" : "cold");
            Cue(JobCue.Select);
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            if (_holding >= 0) { Decide(input); return; }
            if (_busy > 0f) return;
            switch (input)
            {
                case JobInput.Up: _row = Wrap(_row - 1, Rows); Cue(JobCue.Select); break;
                case JobInput.Down: _row = Wrap(_row + 1, Rows); Cue(JobCue.Select); break;
                case JobInput.Left: _col = Wrap(_col - 1, Seats); Cue(JobCue.Select); break;
                case JobInput.Right: _col = Wrap(_col + 1, Seats); Cue(JobCue.Select); break;
                case JobInput.Use:
                    if (_searched[_row * Seats + _col]) Cue(JobCue.Bad);
                    else { _busy = SearchSeconds; Cue(JobCue.Work); }
                    break;
            }
        }

        void Decide(JobInput input)
        {
            if (input < JobInput.Option1) return;
            if (input == Answer(_holding)) { Sum.Satisfaction += 3f; _note = K("right"); Cue(JobCue.Good); }
            else if (_holding == Bag)
            {
                Finish(false, new JobOutcome { Cash = -50, Satisfaction = -15f, DelaySeconds = 1200f });
                return;
            }
            else { Sum.Satisfaction -= 3f; _note = K("wrong"); Mistake(); }
            _holding = -1;
            InstructionKey = K("do");
            Progress = ++_done / (float)Items;
            if (_done < Items) return;
            Sum.DelaySeconds = Elapsed;
            Finish(Mistakes <= 1, Sum);
        }

        protected override void Write(List<JobLine> lines)
        {
            lines.Add(Line(K("found"), _done.ToString(), Items.ToString()));
            lines.Add(Line(K("time"), ((int)Math.Max(0f, TimeLimit - Elapsed)).ToString()));
            if (_holding >= 0)
            {
                lines.Add(Line(K("item." + Names[_holding])));
                lines.Add(Line(K("opt.register")));
                lines.Add(Line(K("opt.owner")));
                lines.Add(Line(K("opt.police")));
                lines.Add(Line(K("opt.bin")));
                return;
            }
            for (int r = 0; r < Rows; r++)
            {
                var cells = new string[Seats];
                for (int c = 0; c < Seats; c++)
                {
                    string mark = !_searched[r * Seats + c] ? "?" : _seat[r * Seats + c] >= 0 ? "*" : "-";
                    cells[c] = r == _row && c == _col ? "[" + mark + "]" : " " + mark + " ";
                }
                lines.Add(Choice(K("row"), r == _row, (r + 1).ToString(), string.Join(" ", cells)));
            }
            if (_busy > 0f) lines.Add(Line(K("searching")));
            else if (_note != null) lines.Add(Line(_note));
        }
    }
}
