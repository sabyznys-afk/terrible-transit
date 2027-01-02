using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Save;
using TerribleTransit.Stations;
using TerribleTransit.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using Screen = TerribleTransit.UI.Screen;

namespace TerribleTransit.Game
{
    /// <summary>
    /// -ttSmoke &lt;folder&gt; in the built game (muted, like every -tt run): goes through the real menu to level 15 (the demo: its last
    /// level), drives, leaves the
    /// route, runs into a building, backs out, returns to the road and pauses, then (with the shop, so not in the demo) goes through the garage and company
    /// pages, drives a bought bus and a fixed line, and reads the company back from its file, pressing the same keys a player presses
    /// (<see cref="GameKeys"/>). Writes numbered pictures with the UI and smoke.json into the folder and quits with 0 only if every
    /// step worked and nothing logged an error. Its company is kept inside the folder; the player's save is not touched.
    /// Start it in a window (not -batchmode), or there are no pictures.
    /// </summary>
    public sealed class SmokeRun : MonoBehaviour
    {
        public const string Switch = "-ttSmoke";
        public const int Level = 15;
        /// <summary>The whole run, in real seconds, before it is given up.</summary>
        public const float LimitSeconds = 240f;
        /// <summary>What the garage and company part may take on top, where there is a shop (see <see cref="Tour"/>).</summary>
        public const float TourSeconds = 140f;

        public DemoGame Game; public string Folder;
        /// <summary>Quit the program when done; a test keeps it running.</summary>
        public bool QuitWhenDone = true;
        public bool Done { get; private set; }
        public bool Succeeded { get; private set; }
        public string Report { get; private set; } = "";

        readonly List<string> _errors = new List<string>(), _steps = new List<string>(), _pictures = new List<string>();
        string _step = "start", _failure; float _began; int _shot;

        public static string RequestedFolder() => FolderFrom(Environment.GetCommandLineArgs());

        public static string FolderFrom(string[] args)
        {
            int i = Array.IndexOf(args, Switch);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        /// <summary>A company of its own for each run, inside the output folder.</summary>
        public static CompanyStorage Storage(string folder) =>
            new CompanyStorage(new CompanySaveStore(Path.Combine(folder, "save_" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture))), () => "");

        void Awake() { Application.runInBackground = true; Application.logMessageReceived += OnLog; }
        void OnDestroy() { Application.logMessageReceived -= OnLog; Application.quitting -= Closing; GameKeys.Reset(); }

        void OnLog(string message, string trace, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && _errors.Count < 50) _errors.Add(type + ": " + message);
        }

        void Start() { _began = Time.realtimeSinceStartup; Directory.CreateDirectory(Folder); Application.quitting += Closing; StartCoroutine(Run()); }

        /// <summary>The game is going away although the run has not finished: say where it was, so it is not a run that left nothing.</summary>
        public void Closing()
        {
            if (Done || _began <= 0f) return;
            bool menu = Game != null && Game.Menu != null && Game.Menu.Flow != null && Game.Menu.Flow.QuitRequested;
            QuitWhenDone = false;                       // it is quitting already
            Finish((menu ? "quit from the menu" : "closed from outside") + " during step " + _step);
        }

        void Update()
        {
            // a step that threw or never ends must not leave the game running
            if (!Done && _began > 0f && Time.realtimeSinceStartup - _began > LimitSeconds + (HasTour ? TourSeconds : 0f)) Finish("timed out in step " + _step);
        }

        BaseInputModule _pointer;
        Sim.BusRouteFollower Bus => Game.Bus.Controller.Bus;
        static KeyCode Key(string action) => KeyBindings.Active.Primary(action);

        bool? _storedManual;

        IEnumerator Run()
        {
            while (Game.Menu == null || Game.Bus == null) yield return null;
            var menu = Game.Menu;
            // the run drives by the automatic box whatever this machine has stored: with the manual one a held brake does not reverse
            _storedManual = Game.Settings.ManualGearbox; Game.Settings.ManualGearbox = false;
            // the run drives by injected keys. A mouse that merely rests over the window would move the menu focus under it.
            var events = EventSystem.current;
            _pointer = events != null ? events.GetComponent<BaseInputModule>() : null;
            if (_pointer != null && _pointer.enabled) _pointer.enabled = false; else _pointer = null;
            // the demo has fewer levels than Level: it takes its last one
            int level = Math.Min(Level, Game.LevelCount);

            _step = "title";
            if (menu.Flow.Current != Screen.Title) menu.Flow.ShowFromSession(Screen.Title);
            yield return new WaitForSecondsRealtime(3f);
            if (!Check(menu.Open && menu.Flow.Current == Screen.Title && TitleLayout.FirstRows(Game.LevelsOn, Game.DemoMode, Game.HasCampaign)[0] == menu.Flow.Navigator.FocusedId, "the title does not offer Play, Continue or New game")) yield break;
            yield return Picture("title");

            _step = "level select";
            // days: the title offers Continue or New game first; the level list is its own row
            for (int i = 0; i < 12 && menu.Flow.Navigator.FocusedId != "levels" && menu.Flow.Navigator.FocusedId != "solo"; i++) yield return Tap(KeyCode.DownArrow);
            yield return Tap(KeyCode.Return);
            if (!Check(menu.Flow.Current == Screen.Levels, "the Levels row did not open the level page")) yield break;
            for (int i = 0; i < 30 && menu.Flow.Navigator.FocusedId != "level." + level; i++) yield return Tap(KeyCode.DownArrow);
            if (!Check(menu.Flow.Navigator.FocusedId == "level." + level, "level " + level + " cannot be reached")) yield break;
            yield return Picture("level_select");

            _step = "driver seat";
            yield return Tap(KeyCode.Return);
            yield return new WaitForSecondsRealtime(2f);
            if (Game.InDepot) { yield return ThroughDepot(); if (Done) yield break; }
            if (!Check(!menu.Open && !Game.InDepot && Game.Run != null && Game.Run.Rules.Spec.Number == level, "level " + level + " did not start")) yield break;
            if (!Check(Game.Station == StationId.Driver && Game.Roaming, "not in the driver's seat of a free-driving bus")) yield break;
            yield return Picture("driver_seat");

            _step = "drive";
            var throttle = Key(KeyBindings.Throttle);
            float from = Bus.OdometerM, end = Time.time + 60f;
            while (Bus.OdometerM - from < 20f && Time.time < end) { Hold(throttle, true); yield return null; }
            if (!Check(Bus.OdometerM - from >= 20f, "the bus did not drive forward")) yield break;
            yield return Picture("driving");

            _step = "brake";
            var pedal = Key(KeyBindings.Brake);
            end = Time.time + 20f;
            while (Bus.SpeedKph < 18f && Time.time < end) { Hold(throttle, true); yield return null; }
            Hold(throttle, false);
            float fast = Bus.SpeedKph, began = Time.time;
            end = Time.time + 15f;
            // short presses down to half the speed, then held to a stand; let go there, or the bus reverses
            while (Mathf.Abs(Bus.SpeedKph) > 1f && Time.time < end) { Hold(pedal, Bus.SpeedKph < fast / 2f || (Time.time - began) % 0.5f < 0.2f); yield return null; }
            ReleaseKeys();
            if (!Check(fast >= 15f && Mathf.Abs(Bus.SpeedKph) <= 1f, "the brake key did not stop the bus")) yield break;
            yield return Picture("braked");

            _step = "leave the route";
            var brake = Key(KeyBindings.Brake); var left = Key(KeyBindings.SteerLeft); var right = Key(KeyBindings.SteerRight);
            bool offRoad = false, hit = false;
            float heading = Bus.YawDegrees * Mathf.Deg2Rad;
            var targets = SmokeDriver.Targets(Game.RoamWorld, Bus.Position.X, Bus.Position.Z, heading, 6);
            foreach (var target in targets.Concat(targets))
            {
                end = Time.time + 35f;
                int returns = Bus.Returns;
                while (Time.time < end && !hit && Bus.Returns == returns)
                {
                    int steer = SmokeDriver.Steer(Bus.Position.X, Bus.Position.Z, Bus.YawDegrees * Mathf.Deg2Rad, target.X, target.Z);
                    Hold(left, steer < 0); Hold(right, steer > 0);
                    Hold(throttle, Bus.SpeedKph < 22f);
                    if (!offRoad && Bus.OffRoadM > 10f) { offRoad = true; ReleaseKeys(); yield return Picture("off_route"); }
                    hit = offRoad && Bus.EdgeContact;
                    if (!offRoad && Bus.EdgeContact && Bus.SpeedKph < 0.5f) break;      // caught on a post beside the road
                    yield return null;
                }
                if (hit) break;
                ReleaseKeys();
                yield return Tap(Key(KeyBindings.BackToRoad));
                offRoad = false;
                // a few metres on before turning off again, so the next try passes between other posts
                float along = Bus.OdometerM; end = Time.time + 8f;
                while (Bus.OdometerM - along < 5f && Time.time < end) { Hold(throttle, Bus.SpeedKph < 15f); yield return null; }
            }
            ReleaseKeys();
            if (!Check(offRoad, "the bus did not get off the route")) yield break;
            if (!Check(hit, "no building stopped the bus")) yield break;
            yield return new WaitForSecondsRealtime(0.5f);
            if (!Check(Game.RoamWorld.Free(Bus.Box), "the bus is inside something")) yield break;
            yield return Picture("building");

            _step = "reverse";
            // The blow may leave the bus still rolling. The odometer counts both ways, so the bus has to stand before the reverse is
            // measured, or what it rolled on counts as distance backed out.
            end = Time.time + 10f;
            while (Bus.SpeedKph >= 0.5f && Time.time < end) yield return null;
            if (!Check(Bus.SpeedKph < 0.5f, "the bus did not come to a stand after hitting the building")) yield break;
            from = Bus.OdometerM; end = Time.time + 20f;
            var spot = Bus.Position;
            while (Bus.OdometerM - from < 3f && Time.time < end) { Hold(brake, true); yield return null; }
            ReleaseKeys();
            var moved = new Vector2(Bus.Position.X - spot.X, Bus.Position.Z - spot.Z).magnitude;
            if (!Check(moved > 1f && Game.RoamWorld.Free(Bus.Box), "the bus could not back out")) yield break;
            yield return Picture("reversed");

            _step = "back to the road";
            int before = Bus.Returns;
            yield return Tap(Key(KeyBindings.BackToRoad));
            yield return new WaitForSecondsRealtime(0.5f);
            if (!Check(Bus.Returns > before && Bus.OffRoadM < 2f, "back to the road did nothing")) yield break;
            yield return Picture("on_road_again");

            _step = "pause";
            yield return Tap(KeyCode.Escape);
            if (!Check(menu.Open && menu.Paused, "Esc did not open the menu")) yield break;
            yield return Picture("pause_menu");
            if (HasTour) { yield return Tour(); if (Done) yield break; }
            Finish(null);
        }

        // The company side of the full game, through the same pages: buy a later bus, sign a contract, drive that bus, then drive a
        // fixed line with the city bus, and read the company back from its file. The money is put into this run's own save.
        bool HasTour => Game.ShopOpen && !Game.DemoMode;

        IEnumerator Tour()
        {
            var menu = Game.Menu;
            yield return Leave(); if (Done) yield break;

            _step = "garage";
            Game.Economy.Award("smoke.tour", Currency.Cash, 5000);
            Game.Economy.Rank = Math.Max(Game.Economy.Rank, 3);
            yield return Go("garage", Screen.Garage); if (Done) yield break;
            yield return Picture("garage");
            int heritage = BusIndex("bus.heritage"), city = BusIndex("bus.city");
            yield return Focus("bus." + heritage); if (Done) yield break;
            yield return Tap(KeyCode.Return);
            if (!Check(Game.Shop.Owns("bus.heritage") && Game.Shop.SelectedId == "bus.heritage" && Game.ShiftBus == heritage, "the heritage bus was not bought and chosen")) yield break;

            _step = "company";
            yield return Title(); if (Done) yield break;
            yield return Go("garage", Screen.Garage); if (Done) yield break;
            yield return Go("company", Screen.Company); if (Done) yield break;
            string offer = null;
            for (int i = 0; i < 40 && offer == null; i++)
            {
                if (menu.Flow.Navigator.FocusedId.StartsWith("career.offer.", StringComparison.Ordinal)) offer = menu.Flow.Navigator.FocusedId;
                else yield return Tap(KeyCode.DownArrow);
            }
            if (!Check(offer != null, "the company page offers no contract")) yield break;
            yield return Tap(KeyCode.Return);
            if (!Check(Game.Career.Contracts.Count == 1, "the contract was not signed")) yield break;
            yield return Picture("company");
            yield return Go("company-fleet", Screen.Fleet); if (Done) yield break;
            yield return Picture("fleet");
            yield return Tap(KeyCode.Escape);
            yield return Go("company-depot", Screen.Facilities); if (Done) yield break;
            yield return Picture("facilities");

            yield return FreeDrive("heritage_drive"); if (Done) yield break;
            if (!Check(Game.ShiftBus == heritage && Bus.HandlingProfileId == "heritage", "the bus driven is not the one chosen")) yield break;
            yield return Doors("heritage_doors"); if (Done) yield break;
            yield return Leave(); if (Done) yield break;

            _step = "fixed line";
            yield return Go("garage", Screen.Garage); if (Done) yield break;
            yield return Focus("bus." + city); if (Done) yield break;
            yield return Tap(KeyCode.Return);
            yield return Title(); if (Done) yield break;
            yield return Go("routes", Screen.RouteSelect); if (Done) yield break;
            int line = -1;
            for (int i = 0; i < Game.Lines.Count; i++) if (Game.Lines[i].Scenario == "s24") line = i;
            yield return Focus("line." + line); if (Done) yield break;
            yield return Tap(KeyCode.Return);
            yield return new WaitForSecondsRealtime(1f);
            yield return Picture("route_select");
            if (!Check(Game.ShiftRoute == line && Game.ShiftBus == city, "line 24 was not chosen with the city bus")) yield break;
            yield return FreeDrive("line_24_drive"); if (Done) yield break;
            if (!Check(Game.ShiftRoute == line && Game.TransitLineAt(Game.ShiftRoute) != null, "the line driven is not the one chosen")) yield break;
            yield return Doors("line_24_doors"); if (Done) yield break;

            _step = "save and load";
            int shifts = Game.Company.Shifts; double cash = Game.Economy.Get(Currency.Cash);
            if (!Check(Game.SaveCompany(), "the company was not saved")) yield break;
            Game.LoadCompany();
            if (!Check(Game.Shop.Owns("bus.heritage") && Game.Career.Contracts.Count == 1 && Game.Company.Shifts == shifts
                && Math.Abs(Game.Economy.Get(Currency.Cash) - cash) < 0.5, "the company read back is not the one saved")) yield break;
            yield return Leave(); if (Done) yield break;
            yield return Picture("title_again");
        }

        static int BusIndex(string item)
        {
            for (int i = 0; i < DepotCatalog.AllBuses.Count; i++) if (DepotCatalog.AllBuses[i].ItemId == item) return i;
            return -1;
        }

        // moves down the open page to a row
        IEnumerator Focus(string id)
        {
            var at = Game.Menu.Flow.Navigator;
            for (int i = 0; i < 60 && at.FocusedId != id; i++) yield return Tap(KeyCode.DownArrow);
            Check(at.FocusedId == id, "the row " + id + " cannot be reached on " + Game.Menu.Flow.Current);
        }

        IEnumerator Go(string id, Screen page)
        {
            yield return Focus(id); if (Done) yield break;
            yield return Tap(KeyCode.Return);
            Check(Game.Menu.Flow.Current == page, "the row " + id + " did not open " + page);
        }

        IEnumerator Title()
        {
            for (int i = 0; i < 6 && Game.Menu.Flow.Current != Screen.Title; i++) yield return Tap(KeyCode.Escape);
            Check(Game.Menu.Flow.Current == Screen.Title, "the title cannot be reached");
        }

        // out of a shift to the title, by the pause menu
        IEnumerator Leave()
        {
            _step = "leave the shift";
            if (!Game.Menu.Open) yield return Tap(KeyCode.Escape);
            yield return Focus("leave"); if (Done) yield break;
            yield return Tap(KeyCode.Return);
            yield return new WaitForSecondsRealtime(1f);
            Check(Game.Menu.Open && Game.Menu.Flow.Current == Screen.Title, "leaving the shift did not lead to the title");
        }

        // Free drive from the level page with the bus and line chosen before, 20 m down the road and to a stand
        IEnumerator FreeDrive(string picture)
        {
            _step = picture;
            yield return Title(); if (Done) yield break;
            yield return Go("levels", Screen.Levels); if (Done) yield break;
            yield return Focus("level.free"); if (Done) yield break;
            yield return Tap(KeyCode.Return);
            yield return new WaitForSecondsRealtime(2f);
            if (Game.InDepot) { yield return ThroughDepot(); if (Done) yield break; _step = picture; }
            if (!Check(!Game.Menu.Open && Game.Run == null && Game.Station == StationId.Driver, "free driving did not start in the driver's seat")) yield break;
            var throttle = Key(KeyBindings.Throttle); var brake = Key(KeyBindings.Brake);
            float from = Bus.OdometerM, end = Time.time + 60f;
            while (Bus.OdometerM - from < 20f && Time.time < end) { Hold(throttle, true); yield return null; }
            Hold(throttle, false);
            if (!Check(Bus.OdometerM - from >= 20f, "the bus did not drive forward")) yield break;
            yield return Picture(picture);
            end = Time.time + 15f;
            while (Mathf.Abs(Bus.SpeedKph) > 0.5f && Time.time < end) { Hold(brake, true); yield return null; }
            ReleaseKeys();
            Check(Mathf.Abs(Bus.SpeedKph) <= 1f, "the brake key did not stop the bus");
        }

        // the door key opens the doors of a standing bus and shuts them again
        IEnumerator Doors(string picture)
        {
            _step = picture;
            var door = Game.Shift.Door; var key = Key(KeyBindings.Doors);
            yield return new WaitForSecondsRealtime(1f);
            yield return Tap(key);
            float end = Time.time + 10f;
            while (door.State != DoorState.Open && Time.time < end) yield return null;
            if (!Check(door.State == DoorState.Open, "the doors did not open")) yield break;
            yield return Picture(picture);
            yield return Tap(key);
            end = Time.time + 15f;
            while (door.State != DoorState.Closed && Time.time < end) yield return null;
            Check(door.State == DoorState.Closed, "the doors did not shut");
        }

        // A played game starts in the depot: the two jobs the dispatcher insists on, the start, then into the seat and the door shut.
        // The jobs and the seat are taken by call, not walked to.
        IEnumerator ThroughDepot()
        {
            _step = "depot";
            yield return Picture("depot");
            foreach (var job in new[] { DepotTask.Supplies, DepotTask.Battery })
                if (!Check(Game.Depot.State.Prepare(Game.Depot.Me, job), "the job " + job + " could not be done")) yield break;
            if (!Check(Game.Depot.StartShift(), "the dispatcher did not let the bus go")) yield break;
            yield return new WaitForSecondsRealtime(2f);
            yield return Picture("boarding");
            Game.TakeStationFor(Game.Me, StationId.Driver);
            yield return Tap(Key(KeyBindings.Doors));
            float end = Time.time + 15f;
            while (Game.CrewBoarding && Time.time < end) yield return null;
            if (!Check(!Game.CrewBoarding, "the door did not shut behind the crew")) yield break;
            yield return new WaitForSecondsRealtime(0.5f);
            _step = "driver seat";
        }

        static void Hold(KeyCode key, bool down) { if (down) GameKeys.Hold(key); else GameKeys.Release(key); }
        static void ReleaseKeys() => GameKeys.Reset();

        static IEnumerator Tap(KeyCode key)
        {
            GameKeys.Press(key);
            for (int i = 0; i < 4; i++) yield return null;
        }

        bool Check(bool ok, string what)
        {
            if (!ok) Finish(_step + ": " + what);
            return ok;
        }

        IEnumerator Picture(string name)
        {
            string file = (++_shot).ToString("00", CultureInfo.InvariantCulture) + "_" + name + ".png";
            Note(name);
            if (Application.isBatchMode) yield break;          // nothing is drawn to a screen there
            yield return null;
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(UnityEngine.Screen.width, UnityEngine.Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(Folder, file), tex.EncodeToPNG());
            Destroy(tex);
            _pictures.Add(file);
        }

        static string N(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "0" : v.ToString("0.00", CultureInfo.InvariantCulture);

        static string Quoted(string s) => "\"" + string.Concat((s ?? "").Select(c =>
            c == '"' ? "\\\"" : c == '\\' ? "\\\\" : c < ' ' ? "\\u" + ((int)c).ToString("x4") : c.ToString())) + "\"";

        void Note(string name)
        {
            bool bus = Game.Bus != null;
            _steps.Add("{\"step\":" + Quoted(name)
                + (bus ? ",\"x\":" + N(Bus.Position.X) + ",\"z\":" + N(Bus.Position.Z) + ",\"offRouteM\":" + N(Bus.OffRoadM) + ",\"drivenM\":" + N(Bus.OdometerM) : "")
                + ",\"level\":" + Game.ActiveLevel + "}");
        }

        // what the game was doing when a run failed: a stopped clock, an open menu or a bus that never moved look the same from outside
        string State()
        {
            var menu = Game.Menu; bool bus = Game.Bus != null;
            return "{\"seconds\":" + N(Time.realtimeSinceStartup - _began) + ",\"gameSeconds\":" + N(Time.time) + ",\"timeScale\":" + N(Time.timeScale)
                + ",\"focused\":" + (Application.isFocused ? "true" : "false") + ",\"menuOpen\":" + (menu != null && menu.Open ? "true" : "false")
                + ",\"focus\":" + Quoted(menu != null && menu.Flow != null && menu.Open ? menu.Flow.Navigator.FocusedId : "")
                + (bus ? ",\"x\":" + N(Bus.Position.X) + ",\"z\":" + N(Bus.Position.Z) + ",\"kph\":" + N(Bus.SpeedKph) + ",\"offRouteM\":" + N(Bus.OffRoadM)
                    + ",\"drivenM\":" + N(Bus.OdometerM) + ",\"returns\":" + Bus.Returns : "") + "}";
        }

        void Finish(string failure)
        {
            if (Done) return;
            Done = true; _failure = failure;
            if (_pointer != null) _pointer.enabled = true;
            GameKeys.Reset();
            if (_storedManual.HasValue) Game.Settings.ManualGearbox = _storedManual.Value;
            Succeeded = _failure == null && _errors.Count == 0;
            Report = "{\"ok\":" + (Succeeded ? "true" : "false") + ",\"failure\":" + (_failure == null ? "null" : Quoted(_failure))
                + ",\"language\":" + Quoted(Game.Settings.EffectiveLanguage) + ",\"level\":" + Game.ActiveLevel
                + ",\"steps\":[" + string.Join(",", _steps) + "],\"pictures\":[" + string.Join(",", _pictures.Select(Quoted)) + "]"
                + ",\"errors\":[" + string.Join(",", _errors.Select(Quoted)) + "]" + (_failure == null ? "" : ",\"state\":" + State()) + "}";
            try { File.WriteAllText(Path.Combine(Folder, "smoke.json"), Report); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Succeeded = false; Debug.LogWarning("ttSmoke could not write: " + e.Message); }
            Debug.Log("ttSmoke " + Report);
            if (QuitWhenDone) Application.Quit(Succeeded ? 0 : 1);
        }
    }
}
