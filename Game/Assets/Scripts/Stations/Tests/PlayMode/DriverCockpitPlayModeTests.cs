using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;
using TerribleTransit.Localization;
using TerribleTransit.Routes;
using TerribleTransit.Sim;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TerribleTransit.Stations.PlayModeTests
{
    /// <summary>C10 cockpit + HUD scene tests (PlayMode). Written without a Unity run on the authoring machine: see the C10 report.</summary>
    public class DriverCockpitPlayModeTests
    {
        static readonly int[] Turns = { 0, 0, 30, -30, 0, 45, 0, -45, 0, 20, -20, 0 };
        float _oldFixed, _oldScale; readonly List<GameObject> _objs = new List<GameObject>();
        static readonly PlayerId P1 = new PlayerId(1), P2 = new PlayerId(2);

        [SetUp] public void SetUp() { _oldFixed = Time.fixedDeltaTime; _oldScale = Time.timeScale; Time.fixedDeltaTime = 1f / 60f; Time.timeScale = 2f; }
        [TearDown] public void TearDown() { Time.fixedDeltaTime = _oldFixed; Time.timeScale = _oldScale; foreach (var o in _objs) if (o) Object.Destroy(o); _objs.Clear(); }

        static RouteSource Route()
        {
            var specs = new List<string>(); for (int i = 0; i < Turns.Length; i++) specs.Add((i == 0 ? "id: p0\nstart: [0,0,0]\n" : "id: p" + i + "\n") + (Turns[i] == 0 ? "generate:\n  kind: straight\n" : "generate:\n  kind: arc\n  turn_degrees: " + Turns[i] + "\n"));
            return new RouteSource("cockpit", RouteBaker.BakeSpecs(specs).Value);
        }
        static IEnumerator Sim(float seconds) { float t = 0f; while (t < seconds) { yield return new WaitForFixedUpdate(); t += Time.fixedDeltaTime; } }

        sealed class FakeInput : IInputService, IAxisInputSource
        {
            public float Throttle; public bool Pressed(string a, PlayerId p) => false; public string GlyphFor(string a) => a;
            public float Axis(string a, PlayerId p) => a == DriverActions.Throttle ? Throttle : 0f;
        }

        static ILocalization Loc()
        {
            var svc = new LocalizationService("en");
            foreach (var l in new[] { "en", "cs" }) svc.Add(StringTable.Parse(l, File.ReadAllText(Path.Combine(Application.dataPath, "UI/Localization/Tables/" + l + ".txt"))).Value);
            return svc;
        }

        [UnityTest] public IEnumerator Player_Interacts_Becomes_Operator_Drives_Leaves_And_Bus_Returns_To_Clunky_Auto_With_Conflict_For_Second_Player()
        {
            var go = new GameObject("bus"); _objs.Add(go); var bus = go.AddComponent<BusDriveBehaviour>(); bus.Init(Route(), HandlingProfiles.City); bus.SpeedLimitMps = 10f;
            var cockpit = DriverCockpit.Create(go.transform, new StationRegistry(), bus);
            Assert.AreEqual("station.interact.driver", cockpit.PromptKey); Assert.IsNotNull(cockpit.SeatAnchor); Assert.IsNotNull(cockpit.InteractCollider); Assert.AreSame(cockpit.Station, bus.Station);
            var input = new FakeInput(); var inb = go.AddComponent<DriverInputBehaviour>(); inb.Init(input, P1, cockpit.Station, bus);

            yield return Sim(8f); Assert.AreEqual(6f, bus.Controller.Bus.SpeedKph / 3.6f, 0.15f, "nobody seated: Clunky Auto at 60 percent of the limit");
            input.Throttle = 1f;
            yield return Sim(2f); Assert.AreEqual(6f, bus.Controller.Bus.SpeedKph / 3.6f, 0.15f, "input ignored while not the operator");
            var far = cockpit.TryInteract(P1, cockpit.transform.position + Vector3.right * (cockpit.InteractRadius + 1f)); Assert.IsFalse(far.IsOk); Assert.AreEqual(ErrorCode.Denied, far.Code);
            Assert.IsTrue(cockpit.TryInteract(P1, cockpit.transform.position + Vector3.right).IsOk); Assert.AreEqual(P1, cockpit.Operator);

            var second = cockpit.Interact(P2); Assert.IsFalse(second.IsOk, "second player: seat taken"); Assert.AreEqual(P1, cockpit.Operator); Assert.IsFalse(cockpit.Leave(P2).IsOk);
            yield return Sim(8f); Assert.Greater(bus.Controller.Bus.SpeedKph / 3.6f, 10f, "manned: the operator may exceed the limit");

            Assert.IsTrue(cockpit.Leave(P1).IsOk); Assert.IsTrue(cockpit.Operator.IsNone);
            yield return Sim(10f); Assert.AreEqual(6f, bus.Controller.Bus.SpeedKph / 3.6f, 0.15f, "operator left: back to Clunky Auto");
            Assert.IsTrue(cockpit.Interact(P2).IsOk, "seat is free again");
        }

        [UnityTest] public IEnumerator A_Client_Who_Drives_Sees_The_Hud_Without_Being_The_Local_Operator()
        {
            var go = new GameObject("replica"); _objs.Add(go);
            var bus = go.AddComponent<BusDriveBehaviour>(); bus.Init(Route(), HandlingProfiles.City);
            bus.enabled = false;                                   // a client does not simulate
            var view = DriverHudView.Create(Loc(), go.transform);
            var station = go.AddComponent<DriverStation>(); station.Init(new StationRegistry());
            var hud = go.AddComponent<DriverHudPresenter>(); hud.View = view; hud.Bus = bus; hud.Station = station; hud.LocalPlayer = new PlayerId(2);
            float? speed = null;
            hud.UseReplicated = () => true; hud.ReplicatedSpeedKph = () => speed;
            yield return null;
            Assert.IsFalse(view.gameObject.activeSelf, "not driving: hidden");
            speed = 42f; yield return null;
            Assert.IsTrue(view.gameObject.activeSelf); Assert.AreEqual(42, hud.Model.SpeedKph);
            hud.UseReplicated = () => false; yield return null;
            Assert.IsFalse(view.gameObject.activeSelf, "offline again: only the operator sees it");
        }

        [UnityTest] public IEnumerator Driver_Hud_Texts_Are_Localised_Populated_And_Fit_The_1280x800_Canvas()
        {
            var loc = Loc(); var view = DriverHudView.Create(loc, null, false); _objs.Add(view.gameObject);
            var model = new DriverHudModel();
            var bus = new FakeBus { Kph = 50f, Profile = "city" }; model.Update(bus, null, 10f, true);   // over the limit + degraded: every element active
            view.Render(model); yield return null; Canvas.ForceUpdateCanvases();
            var canvasRt = (RectTransform)view.transform; Assert.AreEqual(1280f, canvasRt.rect.width, 0.01f); Assert.AreEqual(800f, canvasRt.rect.height, 0.01f);
            int active = 0; var corners = new Vector3[4];
            foreach (var e in view.Elements)
            {
                if (!e.Text.gameObject.activeSelf) continue; active++;
                Assert.IsFalse(string.IsNullOrWhiteSpace(e.Text.text), e.Current.Key); Assert.IsFalse(e.Text.text.StartsWith("["), "missing localisation key: " + e.Current.Key + " -> " + e.Text.text);
                Assert.IsNotNull(e.Current.Key); Assert.IsTrue(e.Current.Key.StartsWith("hud."), "key namespace");
                var rt = e.Text.rectTransform; rt.GetWorldCorners(corners);
                foreach (var c in corners) { var l = canvasRt.InverseTransformPoint(c); Assert.IsTrue(canvasRt.rect.Contains(new Vector2(l.x, l.y)), e.Current.Key + " outside 1280x800"); }
                Assert.LessOrEqual(e.Text.preferredHeight, rt.rect.height + 0.5f, e.Current.Key + " wraps/overflows its box");
            }
            Assert.AreEqual(6, active, "speed, limit, profile, next stop, over-limit warning, degraded warning");
            // second state: calm, no warnings, Czech
            loc.Language = "cs"; bus.Kph = 20f; model.Update(bus, null, 10f, false); view.Render(model); yield return null; Canvas.ForceUpdateCanvases();
            foreach (var e in view.Elements) if (e.Text.gameObject.activeSelf) { Assert.IsFalse(e.Text.text.StartsWith("["), e.Current.Key); Assert.LessOrEqual(e.Text.preferredHeight, e.Text.rectTransform.rect.height + 0.5f, e.Current.Key); }
            Assert.IsTrue(view.Elements[4].Text.gameObject.activeSelf == false && view.Elements[6].Text.gameObject.activeSelf == false, "warnings hidden when inactive");
        }

        sealed class FakeBus : IBusState
        {
            public float Kph; public string Profile;
            public Float3 Position => Float3.Zero; public Float3 Velocity => Float3.Zero; public Float3 LocalAcceleration => Float3.Zero; public Float3 LocalVelocity => Float3.Zero;
            public float YawDegrees => 0f; public float SpeedKph => Kph; public BusType Type => BusType.CityBus; public string HandlingProfileId => Profile; public uint Tick => 0; public int RouteChunk => 0; public float RouteT => 0f;
        }
    }
}
