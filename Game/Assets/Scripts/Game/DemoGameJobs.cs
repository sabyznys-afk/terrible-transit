using System;
using System.Collections.Generic;
using System.Text;
using TerribleTransit.Audio;
using TerribleTransit.Contracts;
using TerribleTransit.Economy;
using TerribleTransit.Jobs;
using TerribleTransit.Levels;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// The job menu (I, or D-pad left where that axis exists) and the jobs done from it, depot and road alike. A job is started
    /// with the bus standing; while the menu or a job is up the game's own keys are held back and the bus is held, so the
    /// arrows, Space and 1-4 belong to the panel. Host and offline only: the host alone starts jobs, applies what they earn and
    /// keeps the books, and a joining client is told so. Off in automated runs.
    /// </summary>
    public sealed partial class DemoGame
    {
        public const string JobsField = "jobs";
        /// <summary>Metres from the start of the line that count as the depot yard.</summary>
        const float DepotYardM = 30f, DirtPerPassenger = 0.004f;

        enum JobsPanel { Closed, Menu, Playing, Result, Walking }

        public bool JobsOn { get => _jobsOn ?? !Unattended; set => _jobsOn = value; }
        bool? _jobsOn;
        /// <summary>The key that opens the job menu: I, or F4 once the player has given I to something else.</summary>
        static KeyCode JobsKey => KeyBindings.Active.UsedBy(KeyCode.I, null) == null ? KeyCode.I : KeyCode.F4;

        /// <summary>
        /// The job menu or a panel job is up (also in the frame it closes): keys, walking and driving are the panel's. A job done
        /// on foot leaves them to the player.
        /// </summary>
        public bool JobsOwnKeys => _jbPanel != JobsPanel.Closed && _jbPanel != JobsPanel.Walking || _jbClosedFrame == Time.frameCount;
        /// <summary>
        /// The panel holds the bus only while nobody else has the wheel: in co-op a crew mate who drives off simply fails the
        /// job, instead of finding the bus stuck for no visible reason.
        /// </summary>
        public bool JobsHoldBus => (JobsOwnKeys || _wjRamp) && (Cockpit == null || Cockpit.Operator.IsNone || Cockpit.Operator.Equals(Me));
        public Job ActiveJob => _jbPanel == JobsPanel.Playing || _jbPanel == JobsPanel.Walking ? _jbJob : null;
        public JobsHud JobsView => _jbHud;

        JobsPanel _jbPanel;
        List<Job> _jbAll;
        readonly List<Job> _jbGroup = new List<Job>();
        readonly List<JobLine> _jbLines = new List<JobLine>();
        readonly List<JobCue> _jbCues = new List<JobCue>();
        readonly StringBuilder _jbText = new StringBuilder();
        JobsBooks _jbBooks = new JobsBooks();
        JobsHud _jbHud;
        JobsSounds _jbSounds;
        Job _jbJob;
        string _jbKey;
        BusDriveBehaviour _jbBus;
        string _jbBusId;
        JobGroup _jbTab;
        int _jbAt, _jbClosedFrame = -1, _jbStarted, _jbCarried;
        float _jbMoodOwed, _jbRedraw, _jbGrimeIn;
        int _jbPadX, _jbStickX, _jbStickY;
        bool _jbPadXMissing, _jbShiftDone, _jbUnpaid;

        // ------------------------------------------------------------ books (LoadWallet / WalletFields)

        void LoadJobBooks() => _jbBooks = JobsBooks.Parse(Storage.Get(JobsField));
        void AddJobFields(Dictionary<string, string> fields) { if (_jbBooks.Any) fields[JobsField] = _jbBooks.Write(); }

        // ------------------------------------------------------------ every frame

        void TickJobs(float dt)
        {
            if (!JobsOn || Bus == null || Shift == null || InDepot) { HideJobs(); return; }
            if (_jbBus != Bus) NewJobsShift();
            if (!Replica) { TickGrime(dt); TickJobLimits(); }
            TickWorldJobView(dt);

            // the stick and D-pad axes are sampled every frame so that only a fresh push counts
            int padX = PadAxisX(), stickX = JbWay(PlayerAxes.Stick("Stick X")), stickY = JbWay(PlayerAxes.Stick("Stick Y"));
            int pushedX = padX != _jbPadX && padX != 0 ? padX : stickX != _jbStickX ? stickX : 0;
            int pushedY = stickY != _jbStickY ? stickY : 0;
            bool openPad = padX < 0 && padX != _jbPadX;
            _jbPadX = padX; _jbStickX = stickX; _jbStickY = stickY;

            if (HandsOff || Menu != null && Menu.Open) { _jbHud?.Hide(); _jbRedraw = 0f; return; }     // the job waits

            var world = ReadJobWorld();
            var openKey = JobsKey;
            bool toggle = GameKeys.Down(openKey);
            bool acted = false;
            switch (_jbPanel)
            {
                case JobsPanel.Closed:
                    if (toggle || openPad) OpenJobs(world);
                    return;
                case JobsPanel.Menu:
                    if (toggle || JobPressed(JobInput.Cancel, 0, 0)) { CloseJobs(); return; }
                    acted = MenuKeys(world, pushedX, pushedY);
                    break;
                case JobsPanel.Playing:
                    for (var input = JobInput.Use; input <= JobInput.Option4 && _jbJob.State == JobState.Active; input++)
                        if (JobPressed(input, pushedX, pushedY)) { _jbJob.Press(input, world); acted = true; }
                    _jbJob.Step(dt, world);
                    PlayJobCues();
                    if (_jbJob.State == JobState.Abandoned) { GiveUpJob(); _jbPanel = JobsPanel.Menu; acted = true; }
                    else if (_jbJob.State != JobState.Active) { _jbPanel = JobsPanel.Result; ApplyJobOutcome(_jbJob); acted = true; }
                    break;
                case JobsPanel.Walking:
                    WalkJob(dt, world);
                    return;
                case JobsPanel.Result:
                    if (JobPressed(JobInput.Use, 0, 0) || JobPressed(JobInput.Cancel, 0, 0)) { _jbPanel = JobsPanel.Menu; acted = true; }
                    break;
            }
            if (_jbPanel == JobsPanel.Menu && world.SpeedMps > 0.5f) { CloseJobs(); return; }
            _jbRedraw -= Time.unscaledDeltaTime;
            if (!acted && _jbRedraw > 0f && _jbHud != null && _jbHud.Shown) return;
            _jbRedraw = 0.1f;
            DrawJobs(world);
        }

        void HideJobs()
        {
            if (_jbPanel != JobsPanel.Closed) { GiveUpJob(); CloseJobs(); }
            _jbHud?.Hide();
        }

        void CloseJobs()
        {
            _jbPanel = JobsPanel.Closed; _jbClosedFrame = Time.frameCount;
            _jbHud?.Hide();
        }

        // giving a job up after a mistake uses it up, so it cannot be drawn afresh
        void GiveUpJob()
        {
            if (_jbJob == null) return;
            bool was = _jbJob.State == JobState.Active;
            _jbJob.Abandon();
            if (!Replica && (was || _jbPanel == JobsPanel.Playing) && _jbJob.State == JobState.Abandoned && JobLimits.UsesUp(_jbJob))
            {
                _jbBooks.MarkDone(_jbKey);
                SaveCompany();
            }
            SyncWorldJobEffects(null);
        }

        void NewJobsShift()
        {
            HideJobs();
            if (_jbBooks.Any && !Replica) SaveCompany();
            _jbBus = Bus; _jbBusId = DepotCatalog.AllBuses[ShiftBus].Id;
            _jbCarried = 0; _jbMoodOwed = 0f; _jbGrimeIn = 30f; _jbShiftDone = false;
        }

        // finishing a shift puts every job back on offer; restarting one does not
        void TickJobLimits()
        {
            if (Shift.Finished == _jbShiftDone) return;
            _jbShiftDone = Shift.Finished;
            if (!_jbShiftDone) return;
            _jbBooks.ClearDone();
            SaveCompany();
        }

        string JobKey(Job job) => JobLimits.KeyOf(job.Id, ShiftRoute, Shift.DockedStop, Shift.DoneCount, Run?.Leg ?? 0);

        /// <summary>Already paid here or on this shift: the string-table key saying so, else null.</summary>
        string JobSpent(Job job) => _jbBooks.Done(JobKey(job)) ? JobLimits.ReasonOf(job.Id) : null;

        // riders and rain dirty the bus; a filthy one wears on whoever is aboard; a job's mood change waits for somebody to feel it
        void TickGrime(float dt)
        {
            int carried = Shift.Delivered + Shift.LeftAngry + Shift.Aboard;
            if (carried > _jbCarried && !DemoMode) _jbBooks.Change(_jbBusId, -DirtPerPassenger * (carried - _jbCarried));
            _jbCarried = carried;
            if ((_jbGrimeIn -= dt) <= 0f)
            {
                _jbGrimeIn = 30f;
                if (_jbBooks.Cleanliness(_jbBusId) < 0.4f) _jbMoodOwed -= 0.01f;
            }
            if (_jbMoodOwed == 0f || Shift.Aboard == 0) return;
            foreach (var agent in Shift.Sim.Agents) Shift.Sim.AdjustMood(agent.Id, _jbMoodOwed);
            _jbMoodOwed = 0f;
        }

        JobWorld ReadJobWorld()
        {
            float speed = Mathf.Abs(Bus.Controller.Bus.SpeedKph / 3.6f);
            bool night = IsNight;
            return new JobWorld
            {
                SpeedMps = speed,
                ParkingBrake = Parked || JobsHoldBus && speed < 0.5f,
                EngineRunning = !Parked && !NozzleOut && !Shift.Mechanic.OutOfFuel,
                DoorsOpen = Shift.Door.State == DoorState.Open,
                LightsOn = night && !Shift.Damage.IsFailed(BusSystem.Lights),
                AtDepot = BusDistance < DepotYardM || Shift.Finished,
                AtFuelPump = !Replica && (PumpReaches(1) || _stopPump && PumpReaches(2)),
                AtStop = Shift.DockedStop >= 0,
                Night = night,
                Raining = Weather != null && Weather.Look.Rain > 0.05f,
                Fuel = Shift.Mechanic.Fuel / 100f
            };
        }

        // ------------------------------------------------------------ keys

        static int JbWay(float axis) => axis > 0.6f ? 1 : axis < -0.6f ? -1 : 0;

        // the D-pad's sideways axis is not in every Input Manager
        int PadAxisX()
        {
            if (_jbPadXMissing) return 0;
            try { return JbWay(Input.GetAxisRaw("Pad DPad X")); }
            catch (ArgumentException) { _jbPadXMissing = true; return 0; }
        }

        static bool JbDown(KeyCode a, KeyCode b = KeyCode.None, KeyCode c = KeyCode.None) =>
            GameKeys.Down(a) || b != KeyCode.None && GameKeys.Down(b) || c != KeyCode.None && GameKeys.Down(c);

        static bool JobPressed(JobInput input, int pushedX, int pushedY)
        {
            switch (input)
            {
                case JobInput.Use: return JbDown(KeyCode.Space, KeyCode.Return, KeyCode.KeypadEnter) || GameKeys.Down(KeyCode.JoystickButton0);
                case JobInput.Cancel: return JbDown(KeyCode.Backspace, KeyCode.JoystickButton1);
                case JobInput.Left: return pushedX < 0 || JbDown(KeyCode.LeftArrow, KeyCode.A);
                case JobInput.Right: return pushedX > 0 || JbDown(KeyCode.RightArrow, KeyCode.D);
                case JobInput.Up: return pushedY > 0 || JbDown(KeyCode.UpArrow, KeyCode.W, GameKeys.PadUp);
                case JobInput.Down: return pushedY < 0 || JbDown(KeyCode.DownArrow, KeyCode.S, GameKeys.PadDown);
                case JobInput.Option1: return JbDown(KeyCode.Alpha1, KeyCode.Keypad1, KeyCode.JoystickButton2);
                case JobInput.Option2: return JbDown(KeyCode.Alpha2, KeyCode.Keypad2, KeyCode.JoystickButton3);
                case JobInput.Option3: return JbDown(KeyCode.Alpha3, KeyCode.Keypad3, KeyCode.JoystickButton4);
                default: return JbDown(KeyCode.Alpha4, KeyCode.Keypad4, KeyCode.JoystickButton5);
            }
        }

        // ------------------------------------------------------------ the menu

        void OpenJobs(in JobWorld world)
        {
            string no = Replica ? "job.no.client" : world.SpeedMps > 0.3f ? "job.no.moving" : null;
            if (no != null) { Notice = _loc.T(no); _noticeFor = NoticeSeconds; return; }
            if (_jbAll == null) _jbAll = Activities.All();
            if (_jbHud == null) _jbHud = JobsHud.Create(transform);
            _jbPanel = JobsPanel.Menu; _jbRedraw = 0f;
            FillJobGroup();
            JobSound(JobCue.Select);
            DrawJobs(world);
        }

        void FillJobGroup()
        {
            _jbGroup.Clear();
            foreach (var job in _jbAll) if (job.Group == _jbTab) _jbGroup.Add(job);
            _jbAt = Mathf.Clamp(_jbAt, 0, Mathf.Max(0, _jbGroup.Count - 1));
        }

        bool MenuKeys(in JobWorld world, int pushedX, int pushedY)
        {
            int tab = JobPressed(JobInput.Left, pushedX, pushedY) ? -1 : JobPressed(JobInput.Right, pushedX, pushedY) ? 1 : 0;
            if (tab != 0) { _jbTab = (JobGroup)(((int)_jbTab + tab + 3) % 3); _jbAt = 0; FillJobGroup(); JobSound(JobCue.Select); return true; }
            if (_jbGroup.Count == 0) return false;
            int move = JobPressed(JobInput.Up, pushedX, pushedY) ? -1 : JobPressed(JobInput.Down, pushedX, pushedY) ? 1 : 0;
            if (move != 0) { _jbAt = (_jbAt + move + _jbGroup.Count) % _jbGroup.Count; JobSound(JobCue.Select); return true; }
            if (!JobPressed(JobInput.Use, 0, 0)) return false;
            StartJob(_jbGroup[_jbAt], world);
            return true;
        }

        /// <summary>Start a job now; false when the world does not allow it. The seed follows the shift.</summary>
        bool StartJob(Job job, in JobWorld world)
        {
            if (JobSpent(job) != null) { JobSound(JobCue.Bad); return false; }
            if (job is IReadsBus reader)
            {
                var wear = new float[BusDamage.SystemCount];
                for (int i = 0; i < wear.Length; i++) wear[i] = Shift.Damage.Wear((BusSystem)i);
                reader.Read(new BusReport { Cleanliness = _jbBooks.Cleanliness(_jbBusId), Wear = wear });
            }
            int seed = unchecked((int)ShiftSeed * 31 + ++_jbStarted * 7919);
            if (!job.Start(world, seed)) { JobSound(JobCue.Bad); return false; }
            // the place it was started at is what gets used up, wherever it ends
            _jbKey = JobKey(job);
            _jbJob = job; _jbPanel = JobsPanel.Playing; _jbUnpaid = false;
            if (job is Jobs.World.WorldJob) BeginWalking();
            JobSound(JobCue.Select);
            return true;
        }

        // ------------------------------------------------------------ what a job did

        void ApplyJobOutcome(Job job)
        {
            if (Replica) return;
            double before = Economy.Get(Currency.Cash);
            var o = JobCosts.Settle(job.Id, job.Outcome, Math.Floor(before), out _jbUnpaid);
            if (o.Cash > 0) Economy.Award("job-" + Guid.NewGuid().ToString("N"), Currency.Cash, o.Cash);
            else if (o.Cash < 0)
            {
                double cost = Math.Min(-o.Cash, Math.Floor(before));       // a company cannot pay what it does not have
                if (cost > 0) Economy.TrySpend(Currency.Cash, cost, "job:" + job.Id);
            }
            NoteCash(o.FuelLitres > 0f ? LedgerKind.Delivery : job.Group == JobGroup.Depot ? LedgerKind.Maintenance : o.Cash > 0 ? LedgerKind.Fare : LedgerKind.Fine, before);

            _jbMoodOwed += Mathf.Clamp(o.Satisfaction / 100f, -1f, 1f);
            _jbBooks.Change(_jbBusId, o.Cleanliness);
            if (job.Id == "interior" && o.Cleanliness > 0f) ClearLitter();
            ApplyJobCondition(job, o.Condition);
            SyncWorldJobEffects(null);
            if (!_jbUnpaid && JobLimits.UsesUp(job)) _jbBooks.MarkDone(_jbKey);
            if (o.FuelLitres > 0f)
            {
                Shift.Mechanic.SetFuel(Shift.Mechanic.Fuel + o.FuelLitres / FuelSpecNow.TankLitres * 100f);
                SaveFuel();
            }
            // the time lost comes off the level's clock (its other readings are passed on as they stand)
            if (o.DelaySeconds > 0f && Run != null && Run.Status == LevelStatus.Running && !ClockHeld)
                Run.Step(new LevelInput { Dt = o.DelaySeconds, BusHealth01 = BusHealth01, BrokenDown = BrokenDown });
            SaveCompany();
        }

        void ApplyJobCondition(Job job, float change)
        {
            var damage = Shift.Damage;
            int mask = !_jbUnpaid && job.State == JobState.Succeeded && job is IRepairsBus repairs ? repairs.RepairMask : 0;
            for (int i = 0; i < BusDamage.SystemCount; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                var system = (BusSystem)i;
                float wear = damage.Wear(system), after = JobRepairs.WearAfter(job.Id, i, wear, damage.IsFailed(system));
                damage.Mend(system, wear - after);
                if (!Condition.Active) continue;
                Condition.Wear[i] = (byte)Mathf.RoundToInt(damage.Wear(system));
                Condition.Checked |= (byte)(1 << i);
            }
            if (change >= 0f) return;
            var hit = job.Id == "tyres" ? BusSystem.Tyres : job.Id == "fluids" || job.Id == "breakdown" ? BusSystem.Engine
                : job.Id == "wash" || job.Id == "accident" ? BusSystem.Lights : BusSystem.Brakes;
            damage.Strain(hit, -change * BusDamage.WearMax);
        }

        void ClearLitter()
        {
            if (!Condition.Active || _conditionBus == null) return;
            var bus = Conditions.Of(_conditionBus);
            for (int spot = 0; spot < BusCondition.LitterSpots; spot++) if ((Condition.Litter & (1 << spot)) != 0) bus.Pick(spot);
            Condition.Litter = 0; Shift.Litter = 0;
        }

        // ------------------------------------------------------------ sound and picture

        void JobSound(JobCue cue)
        {
            if (Audio == null || GameAudio.AutomatedRun) return;
            if (_jbSounds == null) _jbSounds = new JobsSounds(transform);
            _jbSounds.Play(cue, Audio.BusGain(AudioBusId.Sfx));
        }

        void PlayJobCues()
        {
            _jbCues.Clear();
            _jbJob.TakeCues(_jbCues);
            foreach (var cue in _jbCues) JobSound(cue);
        }

        string JobText(string key, string[] args)
        {
            var format = _loc.T(key);
            if (args == null || args.Length == 0) return format;
            var values = new object[args.Length];
            for (int i = 0; i < args.Length; i++)
                values[i] = args[i] != null && args[i].StartsWith("job.", StringComparison.Ordinal) ? _loc.T(args[i]) : args[i];
            try { return string.Format(format, values); }
            catch (FormatException) { return format; }
        }

        void JobRow(string key, bool selected = false, params string[] args)
        {
            if (selected) _jbText.Append("<color=#FFC857>> ").Append(JobText(key, args)).Append("</color>\n");
            else _jbText.Append(JobText(key, args)).Append('\n');
        }

        static string JbFigure(double v) => Math.Round(v).ToString(System.Globalization.CultureInfo.InvariantCulture);

        void DrawJobs(in JobWorld world)
        {
            if (_jbHud == null) return;
            _jbText.Clear();
            if (_jbPanel == JobsPanel.Menu)
            {
                JobRow("job.menu.group", false, "job.menu.group." + _jbTab.ToString().ToLowerInvariant());
                JobRow("job.menu.company", false, JbFigure(Economy.Get(Currency.Cash)), JbFigure(_jbBooks.Cleanliness(_jbBusId) * 100f));
                _jbText.Append('\n');
                for (int i = 0; i < _jbGroup.Count; i++) JobRow(_jbGroup[i].NameKey, i == _jbAt);
                _jbText.Append('\n');
                if (_jbGroup.Count > 0)
                {
                    var why = JobSpent(_jbGroup[_jbAt]);
                    if (why == null) _jbGroup[_jbAt].CanStart(world, out why);
                    if (why != null) JobRow(why);
                }
                JobRow("job.menu.keys");
                _jbHud.Show(_loc.T("job.menu.title"), -1f, _jbText.ToString());
                return;
            }
            if (_jbPanel == JobsPanel.Playing)
            {
                if (_jbJob.InstructionKey != null) JobRow(_jbJob.InstructionKey);
                _jbText.Append('\n');
                _jbLines.Clear();
                _jbJob.Describe(_jbLines);
                foreach (var line in _jbLines) JobRow(line.Key, line.Selected, line.Args);
                _jbText.Append('\n');
                JobRow("job.menu.play_keys");
                _jbHud.Show(_loc.T(_jbJob.NameKey), _jbJob.Progress, _jbText.ToString());
                return;
            }
            var o = JobCosts.Settle(_jbJob.Id, _jbJob.Outcome, _jbUnpaid ? 0 : double.MaxValue, out _);
            if (_jbUnpaid) JobRow("job.result.unpaid");
            JobRow(_jbJob.State == JobState.Succeeded ? "job.result.done" : "job.result.failed");
            _jbText.Append('\n');
            JbChange("job.result.cash", o.Cash);
            JbChange("job.result.satisfaction", o.Satisfaction);
            JbChange("job.result.cleanliness", o.Cleanliness * 100f);
            JbChange("job.result.condition", o.Condition * 100f);
            JbChange("job.result.fuel", o.FuelLitres);
            JbChange("job.result.delay", o.DelaySeconds);
            _jbText.Append('\n');
            JobRow("job.result.back");
            _jbHud.Show(_loc.T(_jbJob.NameKey), -1f, _jbText.ToString());
        }

        void JbChange(string key, double amount)
        {
            if (Math.Round(amount) != 0) JobRow(key, false, (amount > 0 ? "+" : "") + JbFigure(amount));
        }
    }
}
