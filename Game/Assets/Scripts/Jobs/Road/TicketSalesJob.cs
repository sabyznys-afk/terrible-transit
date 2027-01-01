using System.Collections.Generic;

namespace TerribleTransit.Jobs.Road
{
    /// <summary>
    /// Ticket sales: Left/Right and Use print the asked ticket, Up/Down and Use count out coins,
    /// Option1 takes a coin back, Option2 hands the change over, Option3 refuses a bad note.
    /// </summary>
    public sealed class TicketSalesJob : RoadJob
    {
        internal const int Customers = 4;
        internal const float Patience = 40f;
        internal static readonly int[] Prices = { 8, 4, 22 };
        internal static readonly int[] Coins = { 1, 2, 5, 10, 20 };
        static readonly string[] Types = { "single", "child", "day" };
        static readonly int[] Notes = { 5, 10, 20, 50 };

        readonly int[] _want = new int[Customers], _paid = new int[Customers];
        readonly List<int> _given = new List<int>();
        int _index, _type, _coin, _bad;
        bool _printed;
        float _wait;

        public override string Id => "ticketsales";
        public override JobGroup Group => JobGroup.Passengers;
        protected override string Blocked(in JobWorld world) => !world.AtStop ? K("no.stop") : !world.DoorsOpen ? K("no.doors") : null;

        internal int Want => _want[_index];
        internal int Paid => _paid[_index];
        internal bool BadNote => _index == _bad;
        internal int TypeCursor => _type;
        internal int CoinCursor => _coin;

        protected override void Reset(in JobWorld world)
        {
            _index = 0; _bad = Random.Next(Customers);
            for (int i = 0; i < Customers; i++)
            {
                _want[i] = Random.Next(Prices.Length);
                int first = 0;
                while (Notes[first] < Prices[_want[i]]) first++;
                _paid[i] = Notes[first + Random.Next(System.Math.Min(2, Notes.Length - first))];
            }
            NextCustomer();
        }

        void NextCustomer()
        {
            _printed = false; _type = 0; _coin = 0; _wait = Patience; _given.Clear();
        }

        int Total()
        {
            int sum = 0;
            foreach (var c in _given) sum += c;
            return sum;
        }

        void Leave()
        {
            Progress = (_index + 1) / (float)Customers;
            if (_index + 1 < Customers) { _index++; NextCustomer(); return; }
            Sum.DelaySeconds = Elapsed;
            Finish(Mistakes <= 1, Sum);
        }

        protected override void Advance(float seconds, in JobWorld world)
        {
            _wait -= seconds;
            if (_wait > 0f) return;
            Sum.Satisfaction -= 4f;
            Mistake();
            Leave();
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            switch (input)
            {
                case JobInput.Left: case JobInput.Right:
                    if (!_printed) { _type = Wrap(_type + (input == JobInput.Right ? 1 : -1), Types.Length); Cue(JobCue.Select); }
                    break;
                case JobInput.Up: case JobInput.Down:
                    if (_printed) { _coin = Wrap(_coin + (input == JobInput.Down ? 1 : -1), Coins.Length); Cue(JobCue.Select); }
                    break;
                case JobInput.Use:
                    if (_printed) { _given.Add(Coins[_coin]); Cue(JobCue.Coins); }
                    else if (_type == Want) { _printed = true; Cue(JobCue.Work); }
                    else { Sum.Satisfaction -= 2f; Mistake(); }
                    break;
                case JobInput.Option1:
                    if (_given.Count > 0) { _given.RemoveAt(_given.Count - 1); Cue(JobCue.Select); }
                    break;
                case JobInput.Option2:
                    if (_printed) HandOver();
                    break;
                case JobInput.Option3:
                    if (BadNote) Cue(JobCue.Good);
                    else { Sum.Satisfaction -= 5f; Mistake(); }
                    Leave();
                    break;
            }
        }

        void HandOver()
        {
            int given = Total(), change = Paid - Prices[Want];
            if (BadNote) { Sum.Cash -= given; Mistake(); }
            else
            {
                Sum.Cash += Paid - given;
                if (given == change) { Sum.Satisfaction += 2f; Cue(JobCue.Good); }
                else { if (given < change) Sum.Satisfaction -= 5f; Mistake(); }
            }
            Leave();
        }

        protected override void Write(List<JobLine> lines)
        {
            lines.Add(Line(K("customer"), (_index + 1).ToString(), Customers.ToString()));
            lines.Add(Line(K("asks"), K("type." + Types[Want])));
            lines.Add(Line(K("pays"), Paid.ToString()));
            if (BadNote) lines.Add(Line(K("odd")));
            lines.Add(Line(K("patience"), ((int)System.Math.Ceiling(_wait)).ToString()));
            if (!_printed)
                for (int i = 0; i < Types.Length; i++) lines.Add(Choice(K("price"), i == _type, K("type." + Types[i]), Prices[i].ToString()));
            else
            {
                for (int i = 0; i < Coins.Length; i++) lines.Add(Choice(K("coin"), i == _coin, Coins[i].ToString()));
                lines.Add(Line(K("given"), Total().ToString()));
                lines.Add(Line(K("opt.back")));
                lines.Add(Line(K("opt.hand")));
            }
            lines.Add(Line(K("opt.refuse")));
        }
    }
}
