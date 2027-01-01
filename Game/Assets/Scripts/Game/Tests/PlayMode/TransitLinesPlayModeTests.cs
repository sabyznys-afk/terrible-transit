using System.Collections;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.CityGen;
using TerribleTransit.Contracts;
using TerribleTransit.Crew;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TerribleTransit.Game.PlayModeTests
{
    /// <summary>The three fixed lines in the demo scene: listed, restricted to their buses, their own stops, night look, timetable and report.</summary>
    public class TransitLinesPlayModeTests
    {
        sealed class Idle : IInputService
        {
            public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
        }

        float _scale; Scene _previous, _isolated;
        DemoGame _game;

        [SetUp] public void SetUp()
        {
            GameKeys.Reset();
            _scale = Time.timeScale; Time.timeScale = 4f; _previous = SceneManager.GetActiveScene();
            _isolated = SceneManager.CreateScene("TransitLinesTest", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(_isolated);
        }

        [UnityTearDown] public IEnumerator TearDown()
        {
            GameKeys.Reset();
            Time.timeScale = _scale;
            SceneManager.SetActiveScene(_previous);
            var demo = SceneManager.GetSceneByPath("Assets/Scenes/Demo.unity");
            if (demo.isLoaded) yield return SceneManager.UnloadSceneAsync(demo);
            yield return SceneManager.UnloadSceneAsync(_isolated);
        }

        IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Demo.unity", new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D));
#else
            yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
#endif
            yield return null; yield return null;
            _game = Object.FindFirstObjectByType<DemoGame>();
            _game.RoadEvents = false;
        }

        int LineOf(string id)
        {
            for (int i = 0; i < _game.Lines.Count; i++) if (_game.Lines[i].Id == id) return i;
            Assert.Fail("no line " + id); return -1;
        }

        IEnumerator Drive(string id, int bus = 0)
        {
            _game.Select(bus, LineOf(id));
            Assert.AreEqual("", _game.RouteRefused, id);
            _game.SpawnBus(new Idle()); _game.WalkControls = () => default(CrewInput);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
        }

        [UnityTest] public IEnumerator The_Fixed_Lines_Follow_The_Generated_Ones()
        {
            yield return Load();
            var ids = _game.Lines.Select(l => l.Id).ToList();
            CollectionAssert.AreEqual(new[] { "x1", "s24", "n7" }, ids.Skip(ids.Count - 3).ToArray(), "appended last: line indices go over the wire");
            CollectionAssert.AreEqual(new[] { "old_town", "north_run", "east_side" }, ids.Skip(ids.Count - 6).Take(3).ToArray());
        }

        [UnityTest] public IEnumerator Each_Line_Drives_With_Its_Own_Stops_And_Crowd()
        {
            yield return Load();
            foreach (var line in TransitLines.All)
            {
                yield return Drive(line.Id);
                Assert.AreSame(line, _game.FixedLine);
                Assert.IsTrue(_game.Roaming, line.Id + " is driven freely");
                Assert.IsTrue(_game.Shift.InOrder);
                Assert.AreEqual(line.Stops.Count, _game.Shift.StopCount, line.Id);
                CollectionAssert.AreEqual(line.Stops.Select(s => s.Name).ToArray(), _game.Scenario.Planned.Stops.Select(s => s.Name).ToArray());
                for (int i = 0; i + 1 < line.Stops.Count; i++)
                    Assert.GreaterOrEqual(_game.Shift.Waiting(i).Count + 0.5f, line.Stops[i].MinWaiting, line.Id + " stop " + i);
                Assert.AreEqual(0, _game.Shift.Waiting(line.Stops.Count - 1).Count, "nobody boards at the terminus");
                StringAssert.Contains(line.Number, _game.TransitStrip());
                StringAssert.Contains(line.Stops[0].Name, _game.TransitStrip());
            }
        }

        [UnityTest] public IEnumerator A_Bus_The_Line_Does_Not_Allow_Is_Refused()
        {
            yield return Load();
            int highway = DepotCatalog.BusIndexOf(BusType.HighwayCoach), x1 = LineOf("x1");
            int before = _game.ShiftRoute;
            _game.Select(highway, x1);
            Assert.AreNotEqual("", _game.RouteRefused);
            Assert.AreEqual(before, _game.ShiftRoute, "nothing changed");
            Assert.AreEqual(0, _game.LineForBus(highway, x1), "a bus change leaves the line it cannot drive");
            Assert.AreEqual(x1, _game.LineForBus(0, x1));
        }

        [UnityTest] public IEnumerator The_Night_Line_Is_Dark_With_Its_Own_Sight_Distance()
        {
            yield return Load();
            yield return Drive("n7");
            Assert.AreEqual("night", _game.Weather.CurrentName);
            Assert.AreEqual(90f, RenderSettings.fogEndDistance, 0.5f);
            Assert.AreEqual(90f, _game.Weather.SightM, 0.5f);
            Assert.Greater(Shader.GetGlobalVector("_TT_AirNear").w, 0.02f, "the city's own shaders haze at that distance too");
            Assert.IsNull(_game.Shift.Night, "the night line is a line, not the endless night shift");
            Assert.AreEqual(TransitLines.IndustrialNight.NightIncidents, _game.LineIncidentsLeft.Count);
            _game.Select(0, 0);
            yield return null;
            Assert.AreNotEqual("night", _game.Weather.CurrentName, "another line has the usual sky");
        }

        [UnityTest] public IEnumerator A_Service_Ends_With_A_Report()
        {
            yield return Load();
            yield return Drive("s24");
            Assert.IsNull(_game.Service);
            var spot = _game.Shift.StopSpots[0];
            var bus = _game.Bus.Controller.Bus;
            // a line counts only the road driven: move the progress there the way a resumed shift does, then stand on the route
            bus.Anchor(_game.Shift.StopDistance(0));
            Assert.IsTrue(bus.PlaceAt(spot.X, spot.Z, 0f), "the bus fits at the first stop");
            bus.BackToRoad();
            float deadline = Time.time + 30f;
            while (!_game.Shift.Served(0)) { Assert.Less(Time.time, deadline, "first stop served"); yield return new WaitForFixedUpdate(); }
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            _game.Shift.EndShift();
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); yield return null;
            var report = _game.Service;
            Assert.IsNotNull(report);
            Assert.AreEqual("s24", report.LineId);
            Assert.AreEqual(1, report.Served);
            Assert.AreEqual(3, report.Missed);
            Assert.IsFalse(report.Completed);
            Assert.AreEqual(0, report.Stars);
            Assert.AreEqual(TransitLines.Suburban.Objectives.Count, report.Objectives.Count);
            StringAssert.Contains(_game.ReportLines(report)[0], _game.ShiftHud.Extra);
        }
    }
}
