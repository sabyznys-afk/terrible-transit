using System;
using System.Collections.Generic;

namespace TerribleTransit.Jobs.Depot
{
    /// <summary>
    /// Restocking: four supplies, a budget too small to fill them all. Up/Down choose, Left/Right change the order,
    /// Use sends it. Ticket rolls and a first-aid kit must be aboard; anything over the shelf's room is wasted.
    /// </summary>
    public sealed class RestockJob : DepotJob
    {
        internal static readonly int[] Price = { 2, 3, 9, 1 }, Room = { 12, 6, 2, 10 }, Weight = { 2, 4, 8, 1 };
        /// <summary>Ticket rolls and first aid: the least that must be aboard.</summary>
        internal static readonly int[] Least = { 0, 2, 1, 0 };
        internal readonly int[] Stock = new int[4], Order = new int[4];
        internal int Budget;
        int _at;

        public override string Id => "restock";
        internal int Cost { get { int c = 0; for (int i = 0; i < 4; i++) c += Order[i] * Price[i]; return c; } }

        protected override void Setup(in JobWorld world)
        {
            int full = 0;
            for (int i = 0; i < 4; i++)
            {
                Stock[i] = Random.Next(i == 2 ? 1 : Room[i] / 2 + 1); Order[i] = 0;
                full += (Room[i] - Stock[i]) * Price[i];
            }
            Budget = Math.Max(24, full * 7 / 10);
            _at = 0;
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            switch (input)
            {
                case JobInput.Up: _at = Wrap(_at - 1, 4); Cue(JobCue.Select); break;
                case JobInput.Down: _at = Wrap(_at + 1, 4); Cue(JobCue.Select); break;
                case JobInput.Left: if (Order[_at] > 0) { Order[_at]--; Cue(JobCue.Select); } break;
                case JobInput.Right:
                    if (Cost + Price[_at] > Budget) Bad("budget");
                    else { Order[_at]++; Cue(JobCue.Select); }
                    break;
                case JobInput.Use: Send(); break;
            }
            int got = 0, room = 0;
            for (int i = 0; i < 4; i++) { got += Math.Min(Room[i], Stock[i] + Order[i]); room += Room[i]; }
            if (State == JobState.Active) Progress = got / (float)room;
        }

        void Send()
        {
            float missing = 0f; bool able = true; int wasted = 0;
            for (int i = 0; i < 4; i++)
            {
                int have = Stock[i] + Order[i];
                if (have < Least[i]) able = false;
                wasted += Math.Max(0, have - Room[i]);
                missing += Math.Max(0, Room[i] - have) / (float)Room[i] * Weight[i];
            }
            Finish(able, new JobOutcome { Cash = -Cost, Satisfaction = able ? 8f - missing - wasted : -8f, DelaySeconds = 30f });
        }

        protected override void Write(List<JobLine> lines)
        {
            lines.Add(Line(K("budget_left"), N(Budget - Cost), N(Budget)));
            for (int i = 0; i < 4; i++) lines.Add(Pick(K("row"), i == _at, K("item." + i), N(Stock[i]), N(Room[i]), N(Order[i]), N(Price[i])));
            lines.Add(Line(K("need")));
        }
    }

    /// <summary>
    /// Exterior wash: six panels, each mud, painted advert or glass, each needing its own tools in order.
    /// Left/Right choose the panel; Option1 hose, 2 brush, 3 sponge, 4 squeegee; Use drives out of the wash.
    /// A brush scratches glass and paint; water costs money.
    /// </summary>
    public sealed class WashJob : DepotJob
    {
        const int Hose = 0, Brush = 1, Sponge = 2, Squeegee = 3;
        internal static readonly int[][] Steps = { new[] { Hose, Brush, Hose }, new[] { Sponge, Hose }, new[] { Hose, Squeegee } };
        internal readonly int[] Kind = new int[6], Done = new int[6];
        int _at, _water, _scratches;
        bool _rain;

        public override string Id => "wash";
        internal int Clean { get { int n = 0; for (int i = 0; i < 6; i++) if (Done[i] >= Steps[Kind[i]].Length) n++; return n; } }

        protected override void Setup(in JobWorld world)
        {
            var order = new[] { 0, 1, 2, 3, 4, 5 };
            Shuffle(order);
            int mud = 2 + (int)Math.Round((1f - Math.Max(0f, Math.Min(1f, Report.Cleanliness))) * 2f);
            for (int i = 0; i < 6; i++) { Kind[order[i]] = i < mud ? 0 : 1 + (i - mud) % 2; Done[i] = 0; }
            _at = _water = _scratches = 0; _rain = world.Raining;
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            if (input == JobInput.Left || input == JobInput.Up) { _at = Wrap(_at - 1, 6); Cue(JobCue.Select); return; }
            if (input == JobInput.Right || input == JobInput.Down) { _at = Wrap(_at + 1, 6); Cue(JobCue.Select); return; }
            if (input == JobInput.Use) { DriveOut(); return; }
            int tool = input - JobInput.Option1;
            if (tool < 0 || tool > 3) return;
            if (tool == Hose) _water++;
            var steps = Steps[Kind[_at]];
            if (Done[_at] >= steps.Length) Bad("already");
            else if (steps[Done[_at]] == tool) { Done[_at]++; Good(Done[_at] >= steps.Length ? "panel_clean" : "better", tool == Hose ? JobCue.Pour : JobCue.Work); }
            else if (tool == Brush && Kind[_at] != 0) { _scratches++; Bad("scratch"); }
            else Bad("wrong");
            int got = 0, all = 0;
            for (int i = 0; i < 6; i++) { got += Done[i]; all += Steps[Kind[i]].Length; }
            Progress = got / (float)all;
        }

        void DriveOut()
        {
            int clean = Clean;
            Finish(clean >= 5, new JobOutcome
            {
                Cash = -_water, Satisfaction = clean >= 5 ? 4f : -2f, Cleanliness = clean / 6f * (_rain ? 0.25f : 0.5f),
                Condition = -0.02f * _scratches, DelaySeconds = Elapsed
            });
        }

        protected override void Write(List<JobLine> lines)
        {
            if (_rain) lines.Add(Line(K("rain")));
            for (int i = 0; i < 6; i++)
                lines.Add(Pick(K("row"), i == _at, N(i + 1), K("kind." + Kind[i]), Done[i] >= Steps[Kind[i]].Length ? K("clean") : K("dirty." + Steps[Kind[i]].Length + "." + Done[i])));
            lines.Add(Line(K("tools")));
            lines.Add(Line(K("recipe")));
        }
    }

    /// <summary>
    /// Interior cleaning: eight seats. A seat is seen only when you stand at it. Option1 rubbish bag, 2 scraper,
    /// 3 mop, 4 lost property; Use reports the saloon done. The wrong tool makes it worse.
    /// </summary>
    public sealed class InteriorJob : DepotJob
    {
        public const int Seats = 8;
        const int Nothing = 0, Gum = 3, Spill = 4, Smear = 8;
        /// <summary>By what is seen: the tool (0 bag, 1 scraper, 2 mop, 3 lost property) that deals with it; -1 none.</summary>
        internal static readonly int[] ToolFor = { -1, 0, 0, 1, 2, 3, 3, 3, 1 };
        internal readonly int[] Seen = new int[Seats];
        readonly bool[] _visited = new bool[Seats];
        int _at, _binned, _dirty;

        public override string Id => "interior";
        protected override string Blocked(in JobWorld world) => null;
        internal int Left { get { int n = 0; for (int i = 0; i < Seats; i++) if (Seen[i] != Nothing) n++; return n; } }

        protected override void Setup(in JobWorld world)
        {
            // wrapper, empty paper bag, gum, spill, wallet, heavy paper bag, keys
            var all = new[] { 1, 2, 3, 4, 5, 6, 7, 0 };
            all[7] = Report.Cleanliness < 0.5f ? 3 + Random.Next(2) : 0;
            Shuffle(all);
            for (int i = 0; i < Seats; i++) { Seen[i] = all[i]; _visited[i] = false; }
            _at = _binned = 0; _visited[0] = true; _dirty = Left;
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            switch (input)
            {
                case JobInput.Left: case JobInput.Right: _at ^= 1; break;
                case JobInput.Up: _at = Wrap(_at - 2, Seats); break;
                case JobInput.Down: _at = Wrap(_at + 2, Seats); break;
                case JobInput.Use: SignOff(); return;
                default:
                    if (input >= JobInput.Option1) Treat(input - JobInput.Option1);
                    return;
            }
            _visited[_at] = true; Cue(JobCue.Select);
        }

        void Treat(int tool)
        {
            int what = Seen[_at];
            if (what == Nothing) return;
            if (ToolFor[what] == tool) { Seen[_at] = what == Smear ? Spill : Nothing; Good(tool == 3 ? "handed_in" : "done_seat", JobCue.Work); }
            else if (tool == 0 && ToolFor[what] == 3) { Seen[_at] = Nothing; _binned++; Bad("binned"); }
            else if (tool == 2 && what == Gum) { Seen[_at] = Smear; Bad("smeared"); }
            else Bad("wrong");
            Progress = _dirty > 0 ? 1f - Left / (float)_dirty : 1f;
        }

        void SignOff()
        {
            int left = Left;
            Finish(left <= 1, new JobOutcome
            {
                Cash = -5, Satisfaction = 6f - 3f * left - 8f * _binned - Mistakes,
                Cleanliness = _dirty > 0 ? 0.4f * (_dirty - left) / _dirty : 0f, DelaySeconds = Elapsed
            });
        }

        protected override void Write(List<JobLine> lines)
        {
            for (int i = 0; i < Seats; i++)
                lines.Add(Pick(K("row"), i == _at, N(i / 2 + 1), K(i % 2 == 0 ? "window" : "aisle"), _visited[i] ? K("see." + Seen[i]) : K("unseen")));
            lines.Add(Line(K("tools")));
        }
    }
}
