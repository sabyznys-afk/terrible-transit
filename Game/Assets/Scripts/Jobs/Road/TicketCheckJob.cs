using System.Collections.Generic;

namespace TerribleTransit.Jobs.Road
{
    /// <summary>
    /// Ticket inspection: judge six tickets against today's time, zone and date.
    /// Option1 accept, Option2 penalty fare, Option3 warn, Option4 ask for the student card.
    /// </summary>
    public sealed class TicketCheckJob : RoadJob
    {
        internal enum Fault { None, JustExpired, Expired, Zone, Date, Adult, NoCard }
        enum Kind { Single, Day, Child, Student }
        struct Rider { public Kind Kind; public Fault Fault; public int Zone, Until, Day; }
        internal const int Count = 6;
        static readonly string[] KindKeys = { "single", "day", "child", "student" };

        readonly Rider[] _riders = new Rider[Count];
        int _index, _now, _zone, _day;
        bool _asked;
        string _last;

        public override string Id => "ticketcheck";
        public override JobGroup Group => JobGroup.Passengers;

        internal Fault Current => _riders[_index].Fault;
        internal static JobInput Right(Fault f) => f == Fault.None ? JobInput.Option1 : f == Fault.JustExpired ? JobInput.Option3 : JobInput.Option2;

        protected override void Reset(in JobWorld world)
        {
            _index = 0; _asked = false; _last = null;
            _now = 8 * 60 + Random.Next(600); _zone = 2 + Random.Next(2); _day = 2 + Random.Next(27);
            var faults = new List<Fault> { Fault.None, Fault.None, Fault.JustExpired, Fault.Expired, Fault.Zone, Fault.Date, Fault.Adult, Fault.NoCard };
            Shuffle(faults);
            for (int i = 0; i < Count; i++)
            {
                var f = faults[i];
                Kind kind;
                switch (f)
                {
                    case Fault.JustExpired: case Fault.Expired: kind = Random.Next(2) == 0 ? Kind.Single : Kind.Child; break;
                    case Fault.Zone: kind = Random.Next(2) == 0 ? Kind.Single : Kind.Day; break;
                    case Fault.Date: kind = Kind.Day; break;
                    case Fault.Adult: kind = Kind.Child; break;
                    case Fault.NoCard: kind = Kind.Student; break;
                    default: kind = (Kind)Random.Next(4); break;
                }
                _riders[i] = new Rider
                {
                    Kind = kind, Fault = f,
                    Zone = f == Fault.Zone ? _zone - 1 : _zone + Random.Next(4 - _zone),
                    Until = f == Fault.JustExpired ? _now - 1 - Random.Next(5) : f == Fault.Expired ? _now - 15 - Random.Next(80) : _now + 5 + Random.Next(60),
                    Day = f == Fault.Date ? _day - 1 : _day
                };
            }
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            var r = _riders[_index];
            if (input == JobInput.Option4)
            {
                if (_asked) return;
                _asked = true; Sum.DelaySeconds += 8f; Cue(JobCue.Select);
                if (r.Kind != Kind.Student) Sum.Satisfaction -= 1f;
                return;
            }
            if (input < JobInput.Option1 || input > JobInput.Option3) return;
            Sum.DelaySeconds += 6f;
            if (input == Right(r.Fault))
            {
                _last = K("last.right");
                Sum.Satisfaction += 1f;
                if (input == JobInput.Option2) { Sum.Cash += 12; Cue(JobCue.Coins); }
                else Cue(JobCue.Good);
            }
            else
            {
                _last = K("last.wrong");
                Mistake();
                if (r.Fault == Fault.None) Sum.Satisfaction -= input == JobInput.Option2 ? 6f : 2f;
                else if (r.Fault == Fault.JustExpired && input == JobInput.Option2) Sum.Satisfaction -= 3f;
                else Sum.Cash -= 3;
            }
            _asked = false;
            Progress = (_index + 1) / (float)Count;
            if (_index + 1 < Count) _index++;
            else Finish(Mistakes <= 1, Sum);
        }

        static string Clock(int minutes) => (minutes / 60) + ":" + (minutes % 60).ToString("00");

        protected override void Write(List<JobLine> lines)
        {
            var r = _riders[_index];
            lines.Add(Line(K("today"), Clock(_now), _zone.ToString(), _day.ToString()));
            lines.Add(Line(K("rule.grace")));
            lines.Add(Line(K("rule.card")));
            lines.Add(Line(K("passenger"), (_index + 1).ToString(), Count.ToString()));
            lines.Add(Line(K("rider." + (r.Fault == Fault.Adult ? "adult" : r.Kind == Kind.Child ? "child" : r.Kind == Kind.Student ? "young" : "adult"))));
            lines.Add(Line(K("type." + KindKeys[(int)r.Kind])));
            lines.Add(Line(K("zone"), r.Zone.ToString()));
            if (r.Kind == Kind.Day) lines.Add(Line(K("date"), r.Day.ToString()));
            else lines.Add(Line(K("until"), Clock(r.Until)));
            if (_asked) lines.Add(Line(K("card") + (r.Kind == Kind.Student && r.Fault != Fault.NoCard ? ".yes" : ".no")));
            if (_last != null) lines.Add(Line(_last));
            lines.Add(Line(K("opt.accept")));
            lines.Add(Line(K("opt.fine")));
            lines.Add(Line(K("opt.warn")));
            lines.Add(Line(K("opt.card")));
        }
    }
}
