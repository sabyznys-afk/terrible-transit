using System;
using System.Collections.Generic;

namespace TerribleTransit.Jobs.Road
{
    /// <summary>
    /// Roadworks detour: draw a route across the street grid with the arrows (step back to undo),
    /// Option1 starts over, Use confirms at the far end. Works and low bridges are closed,
    /// narrow streets scrape the bus, and a missed stop upsets whoever waits there.
    /// </summary>
    public sealed class DetourJob : RoadJob
    {
        internal const int Width = 7, Height = 5;
        internal const int Start = 2 * Width, Goal = 2 * Width + Width - 1;
        internal const char Free = '.', Works = '#', Bridge = 'L', Narrow = 'N', Stop = '*';

        readonly char[] _grid = new char[Width * Height];
        readonly List<int> _path = new List<int>();
        string _note;

        public override string Id => "detour";
        public override JobGroup Group => JobGroup.Road;

        internal char Cell(int i) => _grid[i];
        internal int Head => _path[_path.Count - 1];

        protected override void Reset(in JobWorld world)
        {
            var cells = new List<int>();
            for (int i = 0; i < _grid.Length; i++) if (i != Start && i != Goal && i != Start + 3) cells.Add(i);
            for (int attempt = 0; ; attempt++)
            {
                for (int i = 0; i < _grid.Length; i++) _grid[i] = Free;
                _grid[Start + 3] = Works;
                Shuffle(cells);
                for (int i = 0; i < 4; i++) _grid[cells[i]] = Works;
                _grid[cells[4]] = _grid[cells[5]] = Bridge;
                _grid[cells[6]] = _grid[cells[7]] = _grid[cells[8]] = Narrow;
                _grid[cells[9]] = Stop;
                // the stop must lie on a wide way through, else the choice to serve it is empty
                if (Reaches(Start, cells[9]) && Reaches(cells[9], Goal)) break;
                if (attempt < 200) continue;
                for (int i = 0; i < _grid.Length; i++) _grid[i] = Free;
                _grid[Start + 3] = Works;
                break;
            }
            Clear();
        }

        /// <summary>Is there a way over open, wide streets.</summary>
        bool Reaches(int from, int to)
        {
            var seen = new bool[_grid.Length];
            var open = new Stack<int>();
            open.Push(from); seen[from] = true;
            while (open.Count > 0)
            {
                int at = open.Pop();
                if (at == to) return true;
                for (var d = JobInput.Left; d <= JobInput.Down; d++)
                {
                    int next = Neighbour(at, d);
                    if (next < 0 || seen[next] || (_grid[next] != Free && _grid[next] != Stop)) continue;
                    seen[next] = true; open.Push(next);
                }
            }
            return false;
        }

        internal static int Neighbour(int at, JobInput way)
        {
            int x = at % Width, y = at / Width;
            if (way == JobInput.Left) x--; else if (way == JobInput.Right) x++;
            else if (way == JobInput.Up) y--; else y++;
            return x < 0 || x >= Width || y < 0 || y >= Height ? -1 : y * Width + x;
        }

        void Clear()
        {
            _path.Clear(); _path.Add(Start); _note = null; Progress = 0f;
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            if (input == JobInput.Option1) { Clear(); Cue(JobCue.Select); return; }
            if (input == JobInput.Use) { Confirm(); return; }
            if (input < JobInput.Left || input > JobInput.Down) return;
            int next = Neighbour(Head, input);
            if (next < 0) return;
            if (_path.Count > 1 && next == _path[_path.Count - 2]) _path.RemoveAt(_path.Count - 1);
            else if (_grid[next] == Works) { _note = K("closed"); Cue(JobCue.Bad); return; }
            else if (_grid[next] == Bridge) { _note = K("low"); Cue(JobCue.Bad); return; }
            else if (_path.Contains(next)) { _note = K("loop"); Cue(JobCue.Bad); return; }
            else _path.Add(next);
            _note = null; Cue(JobCue.Select);
            Progress = (Head % Width) / (float)Width;
        }

        void Confirm()
        {
            if (Head != Goal) { _note = K("unfinished"); Cue(JobCue.Bad); return; }
            int narrow = 0;
            bool served = Array.IndexOf(_grid, Stop) < 0;
            foreach (var i in _path)
            {
                if (_grid[i] == Narrow) narrow++;
                if (_grid[i] == Stop) served = true;
            }
            Finish(true, new JobOutcome
            {
                DelaySeconds = Math.Max(0, _path.Count - Width) * 15f,
                Satisfaction = 4f - 3f * narrow - (served ? 0f : 8f),
                Condition = -0.03f * narrow
            });
        }

        protected override void Write(List<JobLine> lines)
        {
            for (int y = 0; y < Height; y++)
            {
                var row = new string[Width];
                for (int x = 0; x < Width; x++)
                {
                    int i = y * Width + x;
                    row[x] = i == Head ? "@" : i == Start ? "S" : _path.Contains(i) ? "+" : i == Goal ? "G" : _grid[i].ToString();
                }
                lines.Add(Choice(K("row"), y == Head / Width, string.Join("  ", row)));
            }
            lines.Add(Line(K("legend")));
            lines.Add(Line(K("length"), (_path.Count - 1).ToString()));
            if (_note != null) lines.Add(Line(_note));
            lines.Add(Line(K("opt.clear")));
        }
    }
}
