using System;
using System.Collections.Generic;

namespace TerribleTransit.Jobs.Depot
{
    /// <summary>
    /// Luggage: six bags. Use reads the scale and the tag; Option1 front hold, 2 middle, 3 rear, 4 refuse.
    /// First stop goes to the front, second to the middle, third to the rear; heavy bags over the axles (middle);
    /// no tag or over 30 kg stays behind. A full hold moves the bag elsewhere.
    /// </summary>
    public sealed class LuggageJob : DepotJob
    {
        public const int Bags = 6, Heavy = 23, TooHeavy = 30;
        internal static readonly int[] Room = { 60, 90, 60 };
        internal readonly int[] Stop = new int[Bags], Kilos = new int[Bags];
        internal readonly bool[] Tag = new bool[Bags];
        readonly int[] _load = new int[3];
        bool _read;
        int _bag, _loaded;

        public override string Id => "luggage";
        protected override string Blocked(in JobWorld world) => world.AtDepot || world.AtStop ? null : "job.no.depot_or_stop";
        internal int Bag => _bag;

        protected override void Setup(in JobWorld world)
        {
            for (int i = 0; i < Bags; i++) { Stop[i] = Random.Next(1, 4); Kilos[i] = Random.Next(7, 30); Tag[i] = true; }
            int a = Random.Next(Bags), b = (a + 1 + Random.Next(Bags - 1)) % Bags;
            Tag[a] = false; Kilos[b] = Random.Next(31, 40);
            _load[0] = _load[1] = _load[2] = 0;
            _bag = _loaded = 0; _read = false;
        }

        bool Fits(int hold, int kilos) => _load[hold] + kilos <= Room[hold];

        /// <summary>Where the bag at hand belongs: 0..2 a hold, 3 refused. A full hold makes any other with room right.</summary>
        internal bool Right(int choice)
        {
            int kg = Kilos[_bag];
            if (!Tag[_bag] || kg > TooHeavy) return choice == 3;
            int want = kg > Heavy ? 1 : Stop[_bag] - 1;
            if (Fits(want, kg)) return choice == want;
            bool room = Fits(0, kg) || Fits(1, kg) || Fits(2, kg);
            return room ? choice < 3 && Fits(choice, kg) : choice == 3;
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            if (input == JobInput.Use) { _read = true; Cue(JobCue.Work); return; }
            int choice = input - JobInput.Option1;
            if (choice < 0 || choice > 3) return;
            if (choice < 3 && !Fits(choice, Kilos[_bag])) { Bad("full"); return; }
            if (Right(choice)) Good(choice == 3 ? "refused" : "stowed", JobCue.Work); else Bad("wrong");
            if (choice < 3) { _load[choice] += Kilos[_bag]; _loaded++; }
            _bag++; _read = false;
            Progress = _bag / (float)Bags;
            if (_bag < Bags) return;
            _bag = Bags - 1;
            Finish(Mistakes <= 1, new JobOutcome { Cash = 4 * _loaded - 6 * Mistakes, Satisfaction = 5f - 3f * Mistakes, DelaySeconds = Elapsed });
        }

        protected override void Write(List<JobLine> lines)
        {
            lines.Add(Line(K("bag"), N(_bag + 1), N(Bags)));
            if (_read) lines.Add(Line(K(Tag[_bag] ? "tag" : "no_tag"), N(Kilos[_bag]), N(Stop[_bag])));
            else lines.Add(Line(K("unread")));
            for (int i = 0; i < 3; i++) lines.Add(Line(K("hold." + i), N(_load[i]), N(Room[i])));
            lines.Add(Line(K("refuse")));
            lines.Add(Line(K("rules"), N(Heavy), N(TooHeavy)));
        }
    }

    /// <summary>
    /// Depot parking and handover, in three parts. Reverse into the bay (Left/Right turn the wheel, Down reverses,
    /// Up pulls forward, Use sets the brake); shut the bus down in the right order; then fill in the handover sheet.
    /// </summary>
    public sealed class HandoverJob : DepotJob
    {
        public const float StepM = 0.5f, DegreesPerStep = 4f;
        internal int Phase, Shut, Question, Wheel, FuelShown, Note;
        internal float Side, Gap, Heading;
        internal readonly int[] Acts = new int[4], Figures = new int[3];

        public override string Id => "handover";

        protected override void Setup(in JobWorld world)
        {
            Phase = Shut = Question = Wheel = 0;
            int left = Random.Next(2) == 0 ? -1 : 1;
            Side = left * (0.6f + Random.Next(7) * 0.1f); Heading = (Random.Next(2) == 0 ? -1 : 1) * Random.Next(4, 13); Gap = 6f;
            for (int i = 0; i < 4; i++) Acts[i] = i;
            Shuffle(Acts);
            FuelShown = (int)Math.Round(Math.Max(0f, Math.Min(1f, world.Fuel)) * 100f);
            Figures[0] = FuelShown; Figures[1] = FuelShown >= 15 ? FuelShown - 15 : FuelShown + 30; Figures[2] = FuelShown <= 85 ? FuelShown + 15 : FuelShown - 30;
            Shuffle(Figures);
            Note = 5;                                   // nothing that needs writing up
            float worst = FaultAt;
            for (int i = 0; i < 5; i++) if (Report.WearOf(i) >= worst) { worst = Report.WearOf(i); Note = i; }
            if (Note == 5 && Random.Next(2) == 0) Note = Random.Next(5);
        }

        internal bool Parked => Math.Abs(Side) <= 0.35f && Math.Abs(Heading) <= 6f && Gap >= 0.3f && Gap <= 1.2f;

        protected override void On(JobInput input, in JobWorld world)
        {
            if (Phase == 0) Park(input);
            else if (Phase == 1) ShutDown(input);
            else Sheet(input);
        }

        void Park(JobInput input)
        {
            if (input == JobInput.Left) { Wheel = Math.Max(-2, Wheel - 1); Cue(JobCue.Select); }
            else if (input == JobInput.Right) { Wheel = Math.Min(2, Wheel + 1); Cue(JobCue.Select); }
            else if (input == JobInput.Down) Move(1);
            else if (input == JobInput.Up) Move(-1);
            else if (input == JobInput.Use)
            {
                if (!Parked) { Bad("not_in_bay"); return; }
                Phase = 1; Progress = 0.4f; Good("brake_set");
            }
        }

        // way 1 reverses towards the wall
        void Move(int way)
        {
            Heading = Math.Max(-35f, Math.Min(35f, Heading + way * Wheel * DegreesPerStep));
            double a = Heading * Math.PI / 180.0;
            Side += (float)(way * Math.Sin(a) * StepM);
            Gap = Math.Min(10f, Gap - (float)(way * Math.Cos(a) * StepM));
            Cue(JobCue.Work);
            if (Gap <= 0f) { Gap = 0.4f; Bad("bumped"); }
        }

        void ShutDown(JobInput input)
        {
            int o = input - JobInput.Option1;
            if (o < 0 || o > 3 || Acts[o] < Shut) return;
            if (Acts[o] != Shut) { Bad("order"); return; }
            Shut++; Progress = 0.4f + Shut * 0.1f; Cue(JobCue.Good);
            if (Shut == 4) Phase = 2;
        }

        void Sheet(JobInput input)
        {
            int o = input - JobInput.Option1;
            if (Question == 0)
            {
                if (o < 0 || o > 2) return;
                if (Figures[o] != FuelShown) Bad("wrong_figure"); else Good("written");
                Question = 1; Progress = 0.9f;
                return;
            }
            if (o != 0 && o != 1) return;
            if ((o == 0) != (Note < 5)) Bad("wrong_report");
            int bumps = Mistakes;
            Finish(bumps <= 2, new JobOutcome { Cash = 25 - 6 * bumps, Satisfaction = bumps == 0 ? 2f : 0f, Condition = -0.01f * bumps, DelaySeconds = Elapsed });
        }

        protected override void Write(List<JobLine> lines)
        {
            if (Phase == 0)
            {
                lines.Add(Line(K("side"), Tenths((int)Math.Round(Math.Abs(Side) * 10f)), Side > 0.05f ? K("right") : Side < -0.05f ? K("left") : "-"));
                lines.Add(Line(K("gap"), Tenths((int)Math.Round(Gap * 10f))));
                lines.Add(Line(K("angle"), N((int)Math.Round(Heading))));
                lines.Add(Line(K("wheel"), N(Wheel)));
                lines.Add(Line(K("park_help")));
            }
            else if (Phase == 1)
            {
                lines.Add(Line(K("rule")));
                for (int i = 0; i < 4; i++) lines.Add(Line(K("option"), N(i + 1), K("act." + Acts[i]), Acts[i] < Shut ? K("ticked") : "-"));
            }
            else if (Question == 0)
            {
                lines.Add(Line(K("gauge"), N(FuelShown)));
                lines.Add(Line(K("figures"), N(Figures[0]), N(Figures[1]), N(Figures[2])));
            }
            else
            {
                lines.Add(Line(K("note"), K("note." + Note)));
                lines.Add(Line(K("yes_no")));
            }
        }
    }

    /// <summary>
    /// Emergency refuelling at the roadside: make the scene safe (Option1 hazards, Option3 engine off, Left/Right set the
    /// triangle distance, Use places it), pick the right can, pour with Up/Down without flooding the funnel (Use caps it),
    /// prime the fuel line (Use) and start (Option4).
    /// </summary>
    public sealed class EmergencyRefuelJob : DepotJob
    {
        public const float CanLitres = 20f, FunnelLitres = 2f, DrainPerSecond = 1.5f;
        internal static readonly int[] Distances = { 25, 50, 100, 150 };
        internal int Phase, Tilt, Needed, Primed;
        internal float Can, Funnel, Poured;
        internal readonly int[] Fuels = { 0, 1, 2 };   // 0 diesel, 1 petrol, 2 AdBlue, in the order offered
        bool _hazards, _engineOff;
        int _distance, _spills;

        public override string Id => "refuel_emergency";
        protected override string Blocked(in JobWorld world) => world.AtFuelPump ? "job.no.pump" : world.Fuel > 0.15f ? "job.no.fuel_ok" : null;

        protected override void Setup(in JobWorld world)
        {
            Phase = Tilt = Primed = _distance = _spills = 0;
            Needed = world.Night || world.Raining ? 100 : 50;
            Can = CanLitres; Funnel = Poured = 0f;
            _hazards = _engineOff = false;
            Shuffle(Fuels);
        }

        protected override void Tick(float seconds, in JobWorld world)
        {
            base.Tick(seconds, world);
            if (Phase != 2) return;
            float poured = Math.Min(Can, Tilt * seconds);
            Can -= poured; Funnel += poured;
            float drained = Math.Min(Funnel, DrainPerSecond * seconds);
            Funnel -= drained; Poured += drained;
            if (Funnel > FunnelLitres) { Funnel = 0.5f; Tilt = 0; _spills++; Bad("spill"); }
            Progress = 0.3f + 0.5f * Poured / CanLitres;
        }

        protected override void On(JobInput input, in JobWorld world)
        {
            if (Phase == 0) Secure(input);
            else if (Phase == 1)
            {
                int o = input - JobInput.Option1;
                if (o < 0 || o > 2) return;
                if (Fuels[o] != 0) { Bad("wrong_fuel"); return; }
                Phase = 2; Good("diesel");
            }
            else if (Phase == 2)
            {
                if (input == JobInput.Up) { Tilt = Math.Min(3, Tilt + 1); Cue(JobCue.Pour); }
                else if (input == JobInput.Down) { Tilt = Math.Max(0, Tilt - 1); Cue(JobCue.Select); }
                else if (input == JobInput.Use)
                {
                    if (Poured + Funnel < 5f) { Bad("too_little"); return; }
                    Poured += Funnel; Funnel = 0f; Tilt = 0; Phase = 3; Progress = 0.85f; Good("capped");
                }
            }
            else if (input == JobInput.Use)
            {
                Primed += Random.Next(15, 26); Cue(JobCue.Work);
                if (Primed > 100) { Primed = 30; Bad("flooded"); }
            }
            else if (input == JobInput.Option4) Crank();
        }

        void Secure(JobInput input)
        {
            if (input == JobInput.Option1) { _hazards = true; Good("hazards_on"); }
            else if (input == JobInput.Option3) { _engineOff = true; Good("engine_off"); }
            else if (input == JobInput.Left || input == JobInput.Down) { _distance = Math.Max(0, _distance - 1); Cue(JobCue.Select); }
            else if (input == JobInput.Right || input == JobInput.Up) { _distance = Math.Min(Distances.Length - 1, _distance + 1); Cue(JobCue.Select); }
            else if (input == JobInput.Use)
            {
                if (!_hazards || !_engineOff) Bad("not_safe");
                else if (Distances[_distance] != Needed) Bad("triangle_wrong");
                else { Phase = 1; Progress = 0.3f; Good("secured"); }
            }
        }

        void Crank()
        {
            if (Primed < 60 || Primed > 90) { Bad("no_start"); return; }
            Finish(true, new JobOutcome
            {
                Cash = -40 - Math.Round(Poured * 2f) - 10 * _spills, Satisfaction = Math.Max(-12f, -3f - Mistakes),
                FuelLitres = Poured, DelaySeconds = Elapsed
            });
        }

        protected override void Write(List<JobLine> lines)
        {
            if (Phase == 0)
            {
                lines.Add(Line(K(_hazards ? "hazards_done" : "hazards_todo")));
                lines.Add(Line(K(_engineOff ? "engine_done" : "engine_todo")));
                lines.Add(Pick(K("triangle"), true, N(Distances[_distance])));
                lines.Add(Line(K("triangle_rule")));
            }
            else if (Phase == 1) for (int i = 0; i < 3; i++) lines.Add(Line(K("can"), N(i + 1), K("fuel." + Fuels[i])));
            else if (Phase == 2)
            {
                lines.Add(Line(K("pour"), N(Tilt), Tenths((int)(Funnel * 10f)), Tenths((int)FunnelLitres * 10)));
                lines.Add(Line(K("poured"), Tenths((int)(Poured * 10f)), Tenths((int)(Can * 10f))));
                lines.Add(Line(K("pour_help")));
            }
            else
            {
                lines.Add(Line(K("pressure"), N(Primed)));
                lines.Add(Line(K("prime_help")));
            }
        }
    }
}
