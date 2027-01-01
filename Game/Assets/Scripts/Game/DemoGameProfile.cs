using System.Collections.Generic;
using TerribleTransit.Contracts;
using TerribleTransit.Cosmetics;
using TerribleTransit.Stations;
using TerribleTransit.Tutorial;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// A07: the tutorial flow (F04) and the cosmetics loadout (G09, C07) in the game. Both are kept in the company save as one line each
    /// (fields "tutorial.progress" and "cosmetics"); a field this build cannot read is left in the file as it is. Both belong to the local player;
    /// what is worn is shown to the others of a network shift (DR-0015), the tutorial is not.
    /// </summary>
    public sealed partial class DemoGame
    {
        /// <summary>The tutorial prompts, the first-shift hint and the two profile pages on the title are part of a played game. Default: <see cref="KeepProgress"/>.</summary>
        public bool TutorialOn { get; set; }
        /// <summary>Tutorial and cosmetics entries on the title and the candidate-audio rows in the settings. Default: <see cref="KeepProgress"/> (the pictured pages of the automated runs stay as they are).</summary>
        public bool ProfilePages { get; set; }

        TutorialFlow _tutorial;
        /// <summary>The tutorial state; created on first use, so it can be read before any company save was loaded.</summary>
        public TutorialFlow Tutorial { get { if (_tutorial == null) EnsureProfile(); return _tutorial; } private set { _tutorial = value; } }
        TutorialHud _tutorialHud; bool _tutorialUnreadable;
        const float FirstShiftHintSeconds = 8f;
        const string CosmeticsField = CosmeticLoadout.SaveKey;

        public CosmeticCatalog CosmeticCatalog => CosmeticCatalog.Default;
        public CosmeticLoadout Loadout { get; private set; }
        public UnlockProgress CosmeticUnlocks { get; private set; } = new UnlockProgress();
        bool _cosmeticsUnreadable;

        // ------------------------------------------------------------ save
        void EnsureProfile()
        {
            if (_tutorial == null) { _tutorial = new TutorialFlow(TutorialSteps.All); _tutorial.Changed += OnTutorialChanged; }
            if (Loadout == null) Loadout = new CosmeticLoadout(CosmeticCatalog);
        }

        // Restoring the tutorial raises Changed; saving then would write the cosmetics field before it has been read, wiping the saved loadout.
        bool _loadingProfile;
        void OnTutorialChanged(TutorialFlow _) { if (!_loadingProfile) SaveCompany(); }

        void LoadProfile()
        {
            EnsureProfile();
            string tut = Storage?.Get(TutorialSave.Key), cos = Storage?.Get(CosmeticsField);
            _tutorialUnreadable = false;
            _loadingProfile = true;
            try { if (tut != null && !Tutorial.Restore(tut)) _tutorialUnreadable = true; }
            finally { _loadingProfile = false; }
            Loadout = CosmeticLoadout.Parse(CosmeticCatalog, cos, out var status);
            _cosmeticsUnreadable = cos != null && (status == LoadoutParseStatus.Malformed || status == LoadoutParseStatus.FutureVersion);
            RefreshCosmeticUnlocks();
            Loadout.Revalidate(CosmeticUnlocks);
        }

        void AddProfileFields(Dictionary<string, string> more)
        {
            EnsureProfile();
            if (!_tutorialUnreadable) more[TutorialSave.Key] = Tutorial.Serialize();
            if (!_cosmeticsUnreadable) more[CosmeticsField] = Loadout.Write();
        }

        // ------------------------------------------------------------ cosmetics
        public void RefreshCosmeticUnlocks()
        {
            CosmeticUnlocks = new UnlockProgress { Rank = Economy != null ? Economy.Rank : 1, LevelsCompleted = Progress != null ? Progress.PassedCount : 0 };
            if (Achievements != null)
            {
                foreach (var item in CosmeticCatalog.Items) Grant(item.Unlock);
                foreach (var emote in CosmeticCatalog.Emotes) Grant(emote.Unlock);
            }
        }

        void Grant(UnlockRule rule)
        {
            if (rule.Kind == UnlockKind.Achievement && Achievements.IsUnlocked(rule.AchievementId)) CosmeticUnlocks.GrantAchievement(rule.AchievementId);
        }

        public bool IsUnlocked(CosmeticItem item) { RefreshCosmeticUnlocks(); return item.Unlock.IsMetBy(CosmeticUnlocks); }

        /// <summary>
        /// The row of a slot: wear the next item you have unlocked; after the last one wear nothing. Returns what is worn now (null = nothing).
        /// The save is written at once.
        /// </summary>
        public CosmeticItem CycleCosmetic(CosmeticSlot slot)
        {
            EnsureProfile(); RefreshCosmeticUnlocks();
            var items = new List<CosmeticItem>(CosmeticCatalog.InSlot(slot));
            var now = Loadout.Worn(slot);
            int at = now == null ? -1 : items.FindIndex(i => i.Id == now.Id);
            for (int step = 1; step <= items.Count + 1; step++)
            {
                int idx = at + step; if (idx > items.Count) idx -= items.Count + 1;      // -1 is "nothing", so there are Count + 1 places in the ring
                if (idx < 0 || idx >= items.Count) { Loadout.Unequip(slot); break; }
                if (Loadout.Equip(items[idx].Id, CosmeticUnlocks) == EquipResult.Ok) break;
            }
            SaveCompany();
            return Loadout.Worn(slot);
        }

        public static Mesh ToMesh(LowPolyMesh m)
        {
            var mesh = new Mesh { name = "cosmetic" };
            var v = new Vector3[m.VertexCount]; var c = new Color32[m.VertexCount];
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = new Vector3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
                uint rgb = m.Colors[i]; c[i] = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            }
            mesh.vertices = v; mesh.colors32 = c; mesh.triangles = m.Triangles.ToArray(); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------ tutorial
        StationId? _tutStation; float _tutX, _tutZ, _tutDistance; bool _tutPos, _tutDist; DoorState _tutDoor; int _tutDocked = -1; bool _tutWasDocked; float _tutHint, _tutSkipNote;
        bool _tutAutoTried;                       // the day 1 auto start is tried once per game session, so a skip or a failure never loops
        DrivingController _tutCtl;

        /// <summary>Starts the tutorial (or replays it). The steps are every job when playing alone, the player's own jobs in a crew.</summary>
        public void BeginTutorial()
        {
            EnsureProfile();
            var session = Net != null ? Net.Session : null;
            bool manual = Settings != null && Settings.ManualGearbox;     // the gear step is only taught to a player who chose the manual box
            var steps = TutorialSteps.Plan(session != null && session.PlayerCount > 1 ? HatsOf(Me) : null, manual);
            var flow = new TutorialFlow(steps);
            flow.Changed += OnTutorialChanged;
            Tutorial = flow;
            flow.Start(); _tutPos = _tutDist = false;
        }

        public void SkipTutorial() { EnsureProfile(); if (Tutorial.Skip()) { _tutorialHud?.Hide(); _tutSkipNote = 5f; } }

        /// <summary>The fixed key that skips a running tutorial (see TutorialKeys.SkipKeyName).</summary>
        public const KeyCode TutorialSkipKey = KeyCode.F1;

        void OnTutorialShifted(int gear, int dir) => TutorialNotify(TutorialEvent.Shifted, StationId.Driver);

        /// <summary>Follows the bus's current controller (every restart builds a new one) so a real gear change reaches the tutorial.</summary>
        void HookTutorialGears()
        {
            var c = Bus != null ? Bus.Controller : null;
            if (c == _tutCtl) return;
            if (_tutCtl != null) _tutCtl.Shifted -= OnTutorialShifted;
            _tutCtl = c;
            if (_tutCtl != null) _tutCtl.Shifted += OnTutorialShifted;
        }

        /// <summary>Tells the tutorial what happened (ignored unless it is running and waiting for it).</summary>
        public bool TutorialNotify(TutorialEvent ev, StationId? station = null, double amount = 1) => TutorialOn && Tutorial != null && Tutorial.Notify(ev, station, amount);

        void NotifyAction(StationId? station)
        {
            switch (station)
            {
                case StationId.Navigator: TutorialNotify(TutorialEvent.RoutePlotted, station); break;
                case StationId.Conductor: TutorialNotify(TutorialEvent.FareTaken, station); break;
                case StationId.Mechanic: TutorialNotify(TutorialEvent.RepairDone, station); break;
                case StationId.RoofOperator: TutorialNotify(TutorialEvent.LuggageSecured, station); break;
                case StationId.Entertainer: TutorialNotify(TutorialEvent.PassengersEntertained, station); break;
                case StationId.Supervisor: TutorialNotify(TutorialEvent.OrdersChecked, station); break;
            }
        }

        /// <summary>Every frame in a shift: time, and the events that can be seen from the screen's own view (so a client's tutorial moves too).</summary>
        void TickTutorial(float dt)
        {
            if (!TutorialOn || Tutorial == null || Bus == null) return;
            if (_tutorialHud == null) { _tutorialHud = TutorialHud.Create(transform); ApplyScaleToHudCanvas(_tutorialHud.Canvas); }
            if (InDepot || Menu != null && Menu.Open) { _tutorialHud.Hide(); return; }
            HookTutorialGears();
            if (Tutorial.State == TutorialState.NotStarted && !_tutAutoTried && !OnTitle && !LevelOver && Shift != null && !Shift.Finished
                && TutorialPolicy.ShouldAutoStart(Tutorial.State, Company.Shifts, ActiveLevel))
            {
                _tutAutoTried = true; BeginTutorial();            // day 1, first shift: the tutorial starts by itself (skippable at once)
            }
            if (Tutorial.State == TutorialState.Active && GameKeys.Down(TutorialSkipKey)) SkipTutorial();
            if (Tutorial.State == TutorialState.Active)
            {
                Tutorial.Tick(dt);
                var now = Station;
                if (Tutorial.Current != null && Tutorial.Current.RequiresManual && now == StationId.Driver && !ManualGearboxActive) Tutorial.PassStep();   // automatic box: nothing to teach here
                if (now.HasValue && now != _tutStation) TutorialNotify(TutorialEvent.StationEntered, now);
                _tutStation = now;
                if (View.TryCrew(Me.Value, out var c))
                {
                    if (_tutPos) { float d = Mathf.Sqrt((c.X - _tutX) * (c.X - _tutX) + (c.Z - _tutZ) * (c.Z - _tutZ)); if (d < 2f) TutorialNotify(TutorialEvent.Moved, null, d); }
                    _tutX = c.X; _tutZ = c.Z; _tutPos = true;
                }
                float dist = DrivenMetres;
                if (_tutDist && now == StationId.Driver && dist > _tutDistance && dist - _tutDistance < 50f) TutorialNotify(TutorialEvent.Drove, StationId.Driver, dist - _tutDistance);
                _tutDistance = dist; _tutDist = true;
                var door = View.Door;
                if (door != _tutDoor && now == StationId.DoorOperator)
                {
                    if (door == DoorState.Open) TutorialNotify(TutorialEvent.DoorOpened, now);
                    else if (door == DoorState.Closed) TutorialNotify(TutorialEvent.DoorClosed, now);
                }
                _tutDoor = door;
                if (!Replica && Shift != null)
                {
                    if (Shift.DockedStop >= 0 && Shift.DockedStop != _tutDocked && now == StationId.Driver) TutorialNotify(TutorialEvent.StoppedAtStop, now);
                    _tutDocked = Shift.DockedStop;
                }
                else if (Replica)                                     // a client has no shift: the host's picture says when the bus stands at a stop
                {
                    if (View.Docked && !_tutWasDocked && now == StationId.Driver) TutorialNotify(TutorialEvent.StoppedAtStop, now);
                    _tutWasDocked = View.Docked;
                }
                var step = Tutorial.Current;
                string next = step != null && step.Trigger == TutorialEvent.Acknowledged ? _loc.T("tutorial.next") : "";
                if (Tutorial.State == TutorialState.Active)
                    _tutorialHud.Show(_loc.T(Tutorial.CurrentPromptKey), string.Format(_loc.T(TutorialKeys.Progress), Tutorial.StepIndex + 1, Tutorial.StepCount), next, _loc.T(TutorialKeys.SkipHint));
                else _tutorialHud.Hide();
            }
            else if (Tutorial.State == TutorialState.NotStarted && Company.Shifts == 0 && !LevelOver && _tutHint < (TidyHud ? FirstShiftHintSeconds : 20f)
                && !(TidyHud && (StartHintShown || ShiftHud.HelpShown)))      // one hint at a time
            {
                _tutHint += dt;                                   // a few seconds of the first shift: where to find it
                _tutorialHud.Show(_loc.T("tutorial.hint.first"), "", "");
            }
            else if (Tutorial.State == TutorialState.Skipped && _tutSkipNote > 0f && !(TidyHud && StartHintShown))      // one hint at a time
            {
                _tutSkipNote -= dt;                               // a short note after a skip: where to find the tutorial again
                _tutorialHud.Show(_loc.T(TutorialKeys.SkippedNote), "", "");
            }
            else _tutorialHud.Hide();
        }
    }
}
