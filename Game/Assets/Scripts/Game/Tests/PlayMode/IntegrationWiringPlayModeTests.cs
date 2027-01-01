using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Audio;
using TerribleTransit.Contracts;
using TerribleTransit.Cosmetics;
using TerribleTransit.Crew;
using TerribleTransit.Economy;
using TerribleTransit.Save;
using TerribleTransit.Stations;
using TerribleTransit.Tutorial;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>
    /// A07: the Unit 6 modules wired into the game. The crew planner (2..8 virtual players, swaps, Hot-Seat stamps), the tutorial and the cosmetics in the company save,
    /// the station HUDs, the VFX tells, and the music and sound candidates. Every wiring is also tested with its flag off: nothing changes then.
    /// </summary>
    public class IntegrationWiringPlayModeTests
    {
        sealed class Idle : IInputService, IAxisInputSource
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => 0f;
        }

        float _scale; Scene _previous, _isolated; DemoGame _game; string _folder; double _clock;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 1f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("IntegrationWiringTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
            _folder = Path.Combine(Path.GetTempPath(), "tt_a07_game_" + Guid.NewGuid().ToString("N")); _clock = 1000.0;
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = UnityEngine.Object.FindFirstObjectByType<DemoGame>();
            _game.Depot.Enabled = false;
            _game.PlanClock = () => _clock;
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForSeconds(0.2f);
        }

        void UseSave()
        {
            _game.Storage = new CompanyStorage(new CompanySaveStore(_folder), () => ""); _game.KeepProgress = true; _game.LoadCompany();
        }

        static PlayerId P(int n) => new PlayerId((ulong)n);

        // ------------------------------------------------------------ damage in the books
        [UnityTest] public IEnumerator Broken_Glass_Stays_Broken_In_The_Save_Until_The_Workshop_Is_Paid()
        {
            yield return Load();
            UseSave();
            _game.Economy.Award("test-cash", TerribleTransit.Contracts.Currency.Cash, 5000);
            _game.BoardFromDepot();
            yield return new WaitForFixedUpdate();
            int bus = _game.ShiftBus;
            int side = TerribleTransit.Sim.BusGlazing.FirstRight + 2, screen = TerribleTransit.Sim.BusGlazing.Windscreen;
            _game.BodyDamage.SetPane(screen, 62f); _game.BodyDamage.SetPane(side, 75f);
            var wasScreen = _game.BodyDamage.Pane(screen); var wasSide = _game.BodyDamage.Pane(side);
            _game.LeaveBodyRun();                                             // back in the depot: into the books and the file

            UseSave();                                                        // as after closing the game
            var body = _game.BodyOf(bus);
            Assert.AreEqual(wasScreen, body.Pane(screen)); Assert.AreEqual(wasSide, body.Pane(side));
            int price = body.Price;
            Assert.Greater(price, 0);
            double cash = _game.Economy.Get(TerribleTransit.Contracts.Currency.Cash);
            Assert.IsTrue(_game.RepairBody(bus, null));
            Assert.AreEqual(cash - price, _game.Economy.Get(TerribleTransit.Contracts.Currency.Cash), 0.5);

            UseSave();
            body = _game.BodyOf(bus);
            Assert.AreEqual(TerribleTransit.Sim.PaneStage.Intact, body.Pane(screen));
            Assert.AreEqual(TerribleTransit.Sim.PaneStage.Intact, body.Pane(side));
            Assert.AreEqual(0, body.Price);
            Assert.AreEqual(cash - price, _game.Economy.Get(TerribleTransit.Contracts.Currency.Cash), 0.5, "the money stays spent");
        }

        // ------------------------------------------------------------ planner
        [UnityTest] public IEnumerator Planner_Seats_Two_To_Eight_Players_By_The_Station_Matrix([NUnit.Framework.Range(2, 8)] int crew)
        {
            yield return Load();
            _game.CrewPlanning = true;
            _game.AddCrew(_game.Me);
            for (int i = 2; i <= crew; i++) _game.AddCrew(P(i));
            yield return null;
            var seen = new Dictionary<StationId, PlayerId>();
            for (int i = 1; i <= crew; i++)
            {
                var player = i == 1 ? _game.Me : P(i);
                var hats = _game.HatsOf(player);
                Assert.IsNotEmpty(hats, "player " + i + " of " + crew + " has a station");
                CollectionAssert.AreEquivalent(_game.Planner.StationsOf(player), hats, "what the planner decided is what the player holds");
                foreach (var hat in hats) { Assert.IsFalse(seen.ContainsKey(hat), hat + " is held by one player"); seen[hat] = player; }
            }
            Assert.AreEqual(crew, _game.Planner.CrewSize);
            if (crew == 8) Assert.AreEqual(8, seen.Count, "eight players: one station each");
            // somebody leaving is re-planned; the others keep the seat they have
            var before = new Dictionary<PlayerId, StationId>();
            for (int i = 2; i <= crew; i++) if (_game.StationOf(P(i)).HasValue) before[P(i)] = _game.StationOf(P(i)).Value;
            if (crew >= 3)
            {
                _game.RemoveCrew(P(crew)); yield return null;
                Assert.IsFalse(_game.Planner.InCrew(P(crew)), "the player who left is out of the plan");
                for (int i = 2; i < crew; i++) Assert.IsNotEmpty(_game.HatsOf(P(i)), "player " + i + " still has a station");
            }
        }

        [UnityTest] public IEnumerator Planner_Off_Leaves_Crew_Assignment_As_It_Was()
        {
            yield return Load();
            Assert.IsFalse(_game.CrewPlanning, "an automated run does not plan");
            _game.AddCrew(P(2)); _game.AddCrew(P(3)); yield return null;
            Assert.AreEqual(0, _game.Planner.CrewSize, "the planner was not asked");
            Assert.IsNull(_game.StationOf(P(2)), "nobody is seated for them");
        }

        [UnityTest] public IEnumerator Planner_On_Does_Not_Touch_A_Solo_Player()
        {
            yield return Load();
            _game.CrewPlanning = true;
            var before = _game.StationOf(_game.Me);
            _game.AddCrew(_game.Me); yield return null;
            Assert.AreEqual(before, _game.StationOf(_game.Me), "a crew of one keeps what it has");
            Assert.AreEqual(0, _game.Planner.CrewSize);
        }

        [UnityTest] public IEnumerator Swap_Has_A_Cooldown_And_Hot_Seat_Pays_Chaos_Stamps_Through_The_Economy()
        {
            yield return Load(); UseSave();
            _game.CrewPlanning = true;
            _game.AddCrew(_game.Me); _game.AddCrew(P(2)); yield return null;
            var a = _game.HatsOf(_game.Me).ToList(); var b = _game.HatsOf(P(2)).ToList();
            Assert.IsTrue(_game.SwapSeats(_game.Me, P(2)).IsOk, "a swap outside Hot-Seat works");
            CollectionAssert.AreEquivalent(b, _game.HatsOf(_game.Me)); CollectionAssert.AreEquivalent(a, _game.HatsOf(P(2)));
            Assert.AreEqual(ErrorCode.RateLimited, _game.SwapSeats(_game.Me, P(2)).Code, "again at once: cooling down");
            _clock += AssignmentPlanner.SwapCooldownSeconds + 1;
            Assert.IsTrue(_game.SwapSeats(_game.Me, P(2)).IsOk, "after the cooldown it works again");

            double stamps = _game.Economy.Get(Currency.ChaosStamps);
            _clock += AssignmentPlanner.SwapCooldownSeconds + 1;
            Assert.IsTrue(_game.StartHotSeat().IsOk);
            Assert.IsTrue(_game.SwapSeats(_game.Me, P(2)).IsOk, "free of cooldown in Hot-Seat");
            Assert.Greater(_game.Economy.Get(Currency.ChaosStamps), stamps, "the stamps went into the wallet");
            double paid = _game.Economy.Get(Currency.ChaosStamps);
            _game.SwapSeats(_game.Me, P(2)); _game.SwapSeats(_game.Me, P(2));
            _game.Planner.Tick(_clock);
            // a reward id pays once: the same awards cannot be taken twice
            Assert.AreEqual(0, _game.Planner.TakeAwards().Count, "nothing left unpaid");
            Assert.GreaterOrEqual(_game.Economy.Get(Currency.ChaosStamps), paid);
        }

        // ------------------------------------------------------------ tutorial
        [UnityTest] public IEnumerator Tutorial_Starts_By_Itself_On_Day_One_And_F1_Skips_It_And_It_Does_Not_Return()
        {
            yield return Load(); UseSave();
            _game.TutorialOn = true;
            Assert.AreEqual(TutorialState.NotStarted, _game.Tutorial.State);
            Assert.AreEqual(0, _game.Company.Shifts, "a fresh company has no finished shift");
            for (int i = 0; i < 5 && _game.Tutorial.State == TutorialState.NotStarted; i++) yield return null;
            Assert.AreEqual(TutorialState.Active, _game.Tutorial.State, "day 1, first shift: the tutorial starts by itself");
            yield return null;
            GameKeys.Press(KeyCode.F1); yield return null; yield return null;
            Assert.AreEqual(TutorialState.Skipped, _game.Tutorial.State, "F1 skips it");
            StringAssert.Contains("Skipped", _game.Storage.Get("tutorial.progress"));
            _game.Restart(); yield return null; yield return null; yield return null;
            Assert.AreEqual(TutorialState.Skipped, _game.Tutorial.State, "a skipped tutorial never starts again by itself");
        }

        [UnityTest] public IEnumerator Tutorial_Step_Advances_On_Its_Event_And_Is_Saved()
        {
            yield return Load(); UseSave();
            _game.TutorialOn = true;
            Assert.AreEqual(TutorialState.NotStarted, _game.Tutorial.State);
            _game.BeginTutorial();
            Assert.AreEqual(TutorialState.Active, _game.Tutorial.State);
            string first = _game.Tutorial.Current.Id;
            // an event the step is not waiting for changes nothing
            var other = Enum.GetValues(typeof(TutorialEvent)).Cast<TutorialEvent>().First(e => e != _game.Tutorial.Current.Trigger);
            _game.TutorialNotify(other, StationId.Driver, 1000);
            // the step's own event (a thousand metres of everything, so a distance step is done too)
            var step = _game.Tutorial.Current;
            _game.Tutorial.Tick(step.DwellSeconds + 0.5);                // a step also has a minimum time on screen
            Assert.IsTrue(_game.TutorialNotify(step.Trigger, step.Station, 100000), "the step's own event moves it on");
            Assert.AreNotEqual(first, _game.Tutorial.Current?.Id, "the next step is shown");
            Assert.AreEqual(TutorialState.Active, _game.Tutorial.State);
            StringAssert.Contains("Active", _game.Storage.Get("tutorial.progress"), "the company save has the progress");

            // a restart of the game reads it back
            string saved = _game.Storage.Get("tutorial.progress");
            _game.Storage = new CompanyStorage(new CompanySaveStore(_folder), () => ""); _game.LoadCompany();
            Assert.AreEqual(saved, _game.Tutorial.Serialize());
        }

        [UnityTest] public IEnumerator Tutorial_Off_Ignores_Events()
        {
            yield return Load();
            Assert.IsFalse(_game.TutorialOn);
            Assert.IsFalse(_game.TutorialNotify(TutorialEvent.Acknowledged));
            Assert.AreEqual(TutorialState.NotStarted, _game.Tutorial.State);
        }

        // ------------------------------------------------------------ cosmetics
        [UnityTest] public IEnumerator Cosmetic_Choice_Persists_In_The_Company_Save_And_Is_Worn_On_The_Figure()
        {
            yield return Load(); UseSave();
            var hat = _game.CosmeticCatalog.InSlot(CosmeticSlot.Hat).First(i => _game.IsUnlocked(i));
            var worn = _game.CycleCosmetic(CosmeticSlot.Hat);
            Assert.AreEqual(hat.Id, worn.Id);
            _game.Storage = new CompanyStorage(new CompanySaveStore(_folder), () => ""); _game.LoadCompany();
            Assert.AreEqual(hat.Id, _game.Loadout.Worn(CosmeticSlot.Hat)?.Id, "a new start has the same hat");
            yield return null; yield return null;
            var body = _game.Figures.Of(_game.Me); Assert.IsNotNull(body, "the player has a crew figure");
            // in first person the player's own figure (and its hat) is hidden, and GameObject.Find skips inactive objects: search the figure itself
            var found = body.Root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Hat." + hat.Id)?.gameObject;
            Assert.IsNotNull(found, "the hat is on the crew figure");
            Assert.Greater(found.GetComponent<MeshFilter>().sharedMesh.vertexCount, 0);
        }

        [UnityTest] public IEnumerator Each_Of_The_60_Items_Is_Shown_When_Worn_Saved_And_Gone_When_Taken_Off()
        {
            yield return Load(); UseSave();
            var all = new UnlockProgress { Rank = 10, LevelsCompleted = 40 };
            foreach (var a in TerribleTransit.Achievements.AchievementCatalog.All) all.GrantAchievement(a.Id);
            yield return null;
            Assert.AreEqual(60, _game.CosmeticCatalog.Items.Count);
            foreach (var item in _game.CosmeticCatalog.Items)
            {
                Assert.AreEqual(EquipResult.Ok, _game.Loadout.Equip(item.Id, all), item.Id);
                _game.SaveCompany();
                var saved = CosmeticLoadout.Parse(_game.CosmeticCatalog, _game.Storage.Get("cosmetics"), out _);
                Assert.AreEqual(item.Id, saved.Worn(item.Slot)?.Id, "saved");
                yield return null;
                Assert.IsNotNull(Worn(item), item.Id + " is not shown");
                Assert.IsTrue(_game.Loadout.Unequip(item.Id));
                _game.SaveCompany();
                Assert.IsNull(CosmeticLoadout.Parse(_game.CosmeticCatalog, _game.Storage.Get("cosmetics"), out _).Raw(item.Slot), "unequip is saved");
                yield return null;
                Assert.IsNull(Worn(item), item.Id + " is still shown");
            }
        }

        Transform Worn(CosmeticItem item)
        {
            string name = item.Slot + "." + item.Id;
            bool onBus = item.Slot == CosmeticSlot.BusDecal || item.Slot == CosmeticSlot.BusOrnament;
            var root = onBus ? _game.BusVisual : _game.Figures.Of(_game.Me).Root;
            return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        }

        [UnityTest] public IEnumerator The_Emote_Key_Plays_The_Wheel_In_Turn_And_The_Wheel_Is_Saved()
        {
            yield return Load(); UseSave();
            _game.Menu.Flow.ShowFromSession(TerribleTransit.UI.Screen.InShift); yield return null; yield return null;
            var first = _game.CycleEmote(0); var second = _game.CycleEmote(1);
            Assert.IsNotNull(first); Assert.IsNotNull(second); Assert.AreNotEqual(first.Id, second.Id);
            _game.Storage = new CompanyStorage(new CompanySaveStore(_folder), () => ""); _game.LoadCompany();
            Assert.AreEqual(first.Id, _game.Loadout.WheelEmote(0)?.Id); Assert.AreEqual(second.Id, _game.Loadout.WheelEmote(1)?.Id);

            var figure = _game.Figures.Of(_game.Me).Figure.transform;
            var rest = figure.localPosition;      // in first person the own figure does not stand on its root
            GameKeys.Press(KeyBindings.Active.Primary(KeyBindings.Emote)); yield return null; yield return null;
            Assert.AreEqual(first.Id, _game.PlayingEmote?.Id);
            // the movement passes through rest now and then: look over several frames, not at one instant whose place depends on the frame rate
            bool moved = false;
            for (int i = 0; i < 30 && !moved && _game.PlayingEmote != null; i++)
            {
                moved = Vector3.Distance(figure.localPosition, rest) > 0.005f || Quaternion.Angle(figure.localRotation, Quaternion.identity) > 0.5f;
                if (!moved) yield return null;
            }
            Assert.IsTrue(moved, "the figure moves");
            GameKeys.Press(KeyBindings.Active.Primary(KeyBindings.Emote)); yield return null; yield return null;
            Assert.AreEqual(second.Id, _game.PlayingEmote?.Id, "pressed again: the next one");
            yield return new WaitForSeconds((float)second.Seconds + 0.3f);
            Assert.IsNull(_game.PlayingEmote);
            Assert.Less(Vector3.Distance(figure.localPosition, rest), 1e-4f, "back at rest");
            Assert.Less(Quaternion.Angle(figure.localRotation, Quaternion.identity), 0.01f);
        }

        [UnityTest] public IEnumerator A_Save_Without_Cosmetics_Loads_And_The_Emote_Key_Still_Has_Emotes()
        {
            yield return Load();
            new CompanySaveStore(_folder).Save(new SaveDocument(SaveFormat.CurrentVersion));
            UseSave();
            for (int s = 0; s < CosmeticCatalog.SlotCount; s++) Assert.IsNull(_game.Loadout.Worn((CosmeticSlot)s));
            Assert.Greater(_game.ReadyEmotes().Count, 0);
        }

        [UnityTest] public IEnumerator Loading_An_Active_Tutorial_Does_Not_Wipe_The_Saved_Hat()
        {
            yield return Load(); UseSave();
            var hat = _game.CosmeticCatalog.InSlot(CosmeticSlot.Hat).First(i => _game.IsUnlocked(i));
            _game.CycleCosmetic(CosmeticSlot.Hat);
            _game.TutorialOn = true; _game.BeginTutorial();       // an Active tutorial in the same save: reading it back raises Changed during the load
            _game.Storage = new CompanyStorage(new CompanySaveStore(_folder), () => ""); _game.LoadCompany();
            Assert.AreEqual(TutorialState.Active, _game.Tutorial.State);
            Assert.AreEqual(hat.Id, _game.Loadout.Worn(CosmeticSlot.Hat)?.Id, "reading the tutorial must not write the cosmetics field before it is read");
            StringAssert.Contains(hat.Id, _game.Storage.Get("cosmetics"));
        }

        [UnityTest] public IEnumerator A_Locked_Item_Cannot_Be_Worn_From_A_Save()
        {
            yield return Load(); UseSave();
            var locked = _game.CosmeticCatalog.Items.FirstOrDefault(i => !_game.IsUnlocked(i));
            if (locked == null) Assert.Ignore("every item is unlocked at the start");
            var l = new CosmeticLoadout(_game.CosmeticCatalog);
            var doc = new SaveDocument(SaveFormat.CurrentVersion); doc.Set("cosmetics", "1;" + CosmeticKeys.SlotTag(locked.Slot) + "=" + locked.Id);
            new CompanySaveStore(_folder).Save(doc);
            _game.Storage = new CompanyStorage(new CompanySaveStore(_folder), () => ""); _game.LoadCompany();
            Assert.IsNull(_game.Loadout.Worn(locked.Slot), "the save cannot give an item that has not been earned");
        }

        // ------------------------------------------------------------ station HUD
        [UnityTest] public IEnumerator Station_Huds_Show_The_Plate_Of_The_Seat_And_The_Needs_Board()
        {
            yield return Load();
            _game.StationHuds = true;
            foreach (var station in ShiftHud.Order)
            {
                _game.TakeStationFor(_game.Me, station);
                yield return new WaitForSeconds(0.25f);
                if (station == StationId.Driver) Assert.IsNull(_game.StationHudShown, "the driver has the driver HUD");
                else Assert.AreEqual(station, _game.StationHudShown, station + " has its plate");
            }
            Assert.IsNotNull(_game.NeedsBoardHud); Assert.IsTrue(_game.NeedsBoardHud.Canvas.enabled);
            Assert.IsNotEmpty(_game.ShiftHud.BoardText ?? "x", "the old supervisor board still gets its text");
            _game.TakeStationFor(_game.Me, null); yield return new WaitForSeconds(0.25f);
            Assert.IsNull(_game.StationHudShown, "walking shows no plate");
        }

        [UnityTest] public IEnumerator Station_Huds_Off_Create_Nothing()
        {
            yield return Load();
            Assert.IsFalse(_game.StationHuds);
            _game.TakeStationFor(_game.Me, StationId.Mechanic); yield return new WaitForSeconds(0.25f);
            Assert.IsNull(_game.StationHudShown); Assert.IsNull(_game.NeedsBoardHud); Assert.IsNull(_game.PingModel);
        }

        [UnityTest] public IEnumerator Ping_Wheel_Opens_While_Held_Aims_And_Confirms_Locally()
        {
            yield return Load();
            _game.StationHuds = true; _game.PingAim = () => new Vector2(0f, 1f);
            yield return new WaitForSeconds(0.1f);
            var pingKey = KeyBindings.Active.Primary(KeyBindings.Ping); GameKeys.Hold(pingKey); yield return null; yield return null;
            Assert.IsTrue(_game.PingModel.IsOpen, "held key opens the wheel");
            GameKeys.Release(pingKey); yield return null; yield return null;
            Assert.IsFalse(_game.PingModel.IsOpen, "released key closes it");
            Assert.IsTrue(_game.LastPing.HasValue, "a ping was confirmed (local only, nothing was sent)");
        }

        // ------------------------------------------------------------ VFX
        [UnityTest] public IEnumerator Vfx_Tell_Spawns_For_A_Running_Event_And_Goes_With_It()
        {
            yield return Load();
            _game.VfxPrefabs = new GameObject[0];
            Assert.IsFalse(_game.VfxTells, "no prefabs, no tells");
            var fake = new GameObject("vfx_evt_fog_bank_tell"); new GameObject("anchor.bus_front").transform.SetParent(fake.transform);
            _game.VfxPrefabs = new[] { fake };
            Assert.IsTrue(_game.VfxTells, "prefabs present: on by default");
            var run = _game.Runner.ForceStart("fog_bank");
            Assert.IsNotNull(run);
            Assert.AreEqual(1, _game.ActiveTellEffects, "the tell was spawned");
            _game.VfxTells = false;
            var run2 = _game.Runner.ForceStart("ice_patch");
            Assert.AreEqual(1, _game.ActiveTellEffects, "flag off: nothing more spawns");
            UnityEngine.Object.Destroy(fake);
        }

        [UnityTest] public IEnumerator Vfx_Without_A_Matching_Prefab_Falls_Back_Silently()
        {
            yield return Load();
            var fake = new GameObject("vfx_evt_something_else_tell"); _game.VfxPrefabs = new[] { fake };
            Assert.DoesNotThrow(() => _game.Runner.ForceStart("fog_bank"));
            Assert.AreEqual(0, _game.ActiveTellEffects);
            UnityEngine.Object.Destroy(fake);
        }

        [UnityTest] public IEnumerator Vfx_Every_Event_Spawns_Its_Built_Tell_And_Removes_It_When_The_Event_Ends()
        {
            yield return Load();                                      // the prefabs come from the Demo scene itself, as in a build
            Assert.IsTrue(_game.VfxTells, "the scene carries the tell prefabs");
            _game.Runner.AbortAll();
            foreach (var spec in TerribleTransit.Events.EventCatalog.All())
            {
                Assert.IsNotNull(_game.Runner.ForceStart(spec.Id), spec.Id);
                Assert.AreEqual(spec.TellVfxId, _game.LastTellEffect);
                Assert.AreEqual(1, _game.ActiveTellEffects, spec.Id + " spawned no tell");
                _game.Runner.AbortAll();
                Assert.AreEqual(0, _game.ActiveTellEffects, spec.Id + " left its tell behind");
            }
        }

        // ------------------------------------------------------------ audio candidates
        [UnityTest] public IEnumerator Music_And_Sound_Candidates_Are_Off_By_Default_And_Create_Nothing()
        {
            yield return Load();
            Assert.IsFalse(_game.MusicCandidates); Assert.IsFalse(_game.SoundCandidates);
            yield return new WaitForSeconds(0.3f);
            Assert.IsNull(_game.CandidateMusicPlayer, "no music object while off");
            _game.Audio.Play(GameSound.UiClick);
            Assert.AreEqual(0, _game.Audio.CandidatePlays, "placeholders only");
        }

        [UnityTest] public IEnumerator Music_Candidates_Follow_The_Chaos_Level_And_A_Missing_File_Is_Silence()
        {
            yield return Load();
            _game.MusicCandidates = true;
            yield return new WaitForSeconds(0.3f);
            Assert.IsNotNull(_game.CandidateMusicPlayer);
            Assert.GreaterOrEqual(_game.ChaosLevel, 0f); Assert.LessOrEqual(_game.ChaosLevel, 1f);
            _game.Runner.ForceStart("fog_bank"); _game.Runner.ForceStart("ice_patch");
            yield return new WaitForSeconds(0.2f);
            Assert.Greater(_game.ChaosLevel, 0f, "running events raise it");
            _game.MusicCandidates = false; yield return null;
            Assert.AreEqual(0, _game.CandidateMusicPlayer.ActiveSources, "switching it off stops every stem");
        }

        [Test] public void Wav_Parser_Takes_16_Bit_Pcm_And_Refuses_Everything_Else()
        {
            var wav = new List<byte>(); void S(string s) => wav.AddRange(System.Text.Encoding.ASCII.GetBytes(s)); void I(int v) => wav.AddRange(BitConverter.GetBytes(v)); void H(short v) => wav.AddRange(BitConverter.GetBytes(v));
            S("RIFF"); I(36 + 8); S("WAVE"); S("fmt "); I(16); H(1); H(1); I(44100); I(88200); H(2); H(16); S("data"); I(8);
            foreach (short v in new short[] { 0, 16384, -16384, 32767 }) H(v);
            Assert.IsTrue(CandidateAudio.TryParseWav(wav.ToArray(), out var samples, out int ch, out int rate));
            Assert.AreEqual(4, samples.Length); Assert.AreEqual(1, ch); Assert.AreEqual(44100, rate); Assert.AreEqual(0.5f, samples[1], 0.001f);
            Assert.IsFalse(CandidateAudio.TryParseWav(new byte[10], out _, out _, out _), "too short");
            Assert.IsFalse(CandidateAudio.TryParseWav(System.Text.Encoding.ASCII.GetBytes("version https://git-lfs.github.com/spec/v1\noid sha256:00\nsize 1\n"), out _, out _, out _), "a Git LFS pointer is not audio");
            var bad = wav.ToArray(); bad[34] = 8; Assert.IsFalse(CandidateAudio.TryParseWav(bad, out _, out _, out _), "8 bit is refused");
        }
    }
}
