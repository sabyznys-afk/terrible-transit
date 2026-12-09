using System.Collections.Generic;
using System.Linq;
using TerribleTransit.Contracts;
using TerribleTransit.Localization;
using TerribleTransit.Routes;
using TerribleTransit.Sim;
using TerribleTransit.Stations;
using UnityEngine;
using UnityEngine.UI;

namespace TerribleTransit.Game
{
    /// <summary>
    /// First playable scene: one bus, one route, the driver cockpit and its HUD. Everything is placeholder boxes built at start from the
    /// serialized route chunks, string tables and materials (assigned by TerribleTransit.Build.BuildScript.CreateDemoScene).
    /// </summary>
    public sealed class DemoGame : MonoBehaviour
    {
        public TextAsset[] RouteChunks; public TextAsset StringsEn, StringsCs;
        public Material RoadMaterial, BlockMaterial, StopMaterial, GroundMaterial, BusMaterial, GlassMaterial, WheelMaterial;
        public float SpeedLimitMps = 13.9f;   // 50 km/h, PROVISIONAL

        public static readonly PlayerId LocalPlayer = new PlayerId(1);
        public BusDriveBehaviour Bus { get; private set; }
        public DriverCockpit Cockpit { get; private set; }
        public DriverHudView Hud { get; private set; }
        public Camera Camera { get; private set; }
        public Canvas HelpCanvas { get; private set; }
        public Transform BusVisual { get; private set; }

        RouteSource _route; ILocalization _loc; Text _help;
        DriverInputBehaviour _input; GameObject _world;
        Vector3 _prevPos, _curPos; Quaternion _prevRot, _curRot;

        void Start()
        {
            var specs = RouteChunks.Where(t => t != null).OrderBy(t => t.name, System.StringComparer.Ordinal).Select(t => t.text);
            var baked = RouteBaker.BakeSpecs(specs);
            if (!baked.IsOk) { Debug.LogError("Route failed to bake: " + baked.Detail); enabled = false; return; }
            _route = new RouteSource("downtown", baked.Value);

            var loc = new LocalizationService(Application.systemLanguage == SystemLanguage.Czech ? "cs" : "en");
            loc.Add(StringTable.Parse("en", StringsEn.text).Value); loc.Add(StringTable.Parse("cs", StringsCs.text).Value); _loc = loc;

            RouteScenery.Build(_route, RoadMaterial, BlockMaterial, StopMaterial, GroundMaterial);

            var cam = new GameObject("ChaseCamera", typeof(Camera), typeof(AudioListener)); Camera = cam.GetComponent<Camera>(); Camera.farClipPlane = 600f;
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            Hud = DriverHudView.Create(_loc);
            BuildHelp();
            SpawnBus(input: new KeyboardGamepadInput());
        }

        /// <summary>(Re)creates the bus at the route start with the local player seated. Tests pass their own input service.</summary>
        public void SpawnBus(IInputService input)
        {
            if (_world != null) DestroyImmediate(_world);
            _world = new GameObject("BusWorld");

            var sim = new GameObject("BusSim"); sim.transform.SetParent(_world.transform);
            Bus = sim.AddComponent<BusDriveBehaviour>(); Bus.Init(_route, HandlingProfiles.City); Bus.SpeedLimitMps = SpeedLimitMps;
            Cockpit = DriverCockpit.Create(sim.transform, new StationRegistry(), Bus, new Vector3(-0.7f, 0f, 4.5f));
            _input = sim.AddComponent<DriverInputBehaviour>(); _input.Init(input, LocalPlayer, Cockpit.Station, Bus);
            var presenter = sim.AddComponent<DriverHudPresenter>(); presenter.View = Hud; presenter.Bus = Bus; presenter.Station = Cockpit.Station; presenter.LocalPlayer = LocalPlayer;
            Cockpit.Interact(LocalPlayer);

            BusVisual = BuildBusVisual(_world.transform);
            _curPos = _prevPos = Bus.transform.position; _curRot = _prevRot = Bus.transform.rotation;
            BusVisual.SetPositionAndRotation(_curPos, _curRot);
            PlaceCamera(true);
        }

        public void ToggleSeat()
        {
            if (Cockpit.Operator == LocalPlayer) Cockpit.Leave(LocalPlayer); else Cockpit.Interact(LocalPlayer);
        }

        Transform BuildBusVisual(Transform parent)
        {
            var root = new GameObject("BusVisual").transform; root.SetParent(parent, false);
            RouteScenery.Box(root, "Body", new Vector3(0f, 1.6f, 0f), Quaternion.identity, new Vector3(2.5f, 2.4f, 11f), BusMaterial);
            RouteScenery.Box(root, "Windows", new Vector3(0f, 2.1f, -0.2f), Quaternion.identity, new Vector3(2.55f, 0.8f, 9.4f), GlassMaterial);
            RouteScenery.Box(root, "Windscreen", new Vector3(0f, 1.9f, 5.5f), Quaternion.identity, new Vector3(2.3f, 1.3f, 0.06f), GlassMaterial);
            RouteScenery.Box(root, "RearWindow", new Vector3(0f, 2.1f, -5.5f), Quaternion.identity, new Vector3(2f, 0.8f, 0.06f), GlassMaterial);
            foreach (var x in new[] { -0.9f, 0.9f }) RouteScenery.Box(root, "TailLight", new Vector3(x, 0.9f, -5.5f), Quaternion.identity, new Vector3(0.35f, 0.2f, 0.07f), StopMaterial);
            foreach (var x in new[] { -1.2f, 1.2f }) foreach (var z in new[] { -3.8f, 3.8f })
                RouteScenery.Box(root, "Wheel", new Vector3(x, 0.45f, z), Quaternion.identity, new Vector3(0.35f, 0.9f, 0.9f), WheelMaterial);
            return root;
        }

        void BuildHelp()
        {
            var go = new GameObject("Help", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)); HelpCanvas = go.GetComponent<Canvas>(); HelpCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = DriverHudView.Reference; scaler.matchWidthOrHeight = 0.5f;
            var t = new GameObject("HelpText", typeof(RectTransform)).AddComponent<Text>(); var rt = t.rectTransform; rt.SetParent(go.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f); rt.anchoredPosition = new Vector2(-24f, 24f); rt.sizeDelta = new Vector2(520f, 150f);
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize = 20; t.color = Color.white; t.alignment = TextAnchor.LowerRight; t.raycastTarget = false;
            _help = t;
        }

        void Update()
        {
            if (Bus == null) return;
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton0)) ToggleSeat();
            if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.JoystickButton7)) SpawnBus(new KeyboardGamepadInput());
            if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();

            var lines = new List<string> { _loc.T("game.help.drive"), _loc.T(Cockpit.Operator == LocalPlayer ? "game.help.leave" : "game.help.take"), _loc.T("game.help.restart"), _loc.T("game.help.quit") };
            if (Cockpit.Operator != LocalPlayer) lines.Insert(0, _loc.T("game.autopilot"));
            if (Bus.Controller.Bus.AtEnd) lines.Insert(0, _loc.T("game.route_end"));
            var text = string.Join("\n", lines); if (_help.text != text) _help.text = text;
        }

        // The bus moves in FixedUpdate; the picture interpolates between the last two poses so it stays smooth at any frame rate.
        void LateUpdate()
        {
            if (Bus == null) return;
            if (Bus.transform.position != _curPos || Bus.transform.rotation != _curRot) { _prevPos = _curPos; _prevRot = _curRot; _curPos = Bus.transform.position; _curRot = Bus.transform.rotation; }
            float a = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            BusVisual.SetPositionAndRotation(Vector3.Lerp(_prevPos, _curPos, a), Quaternion.Slerp(_prevRot, _curRot, a));
            PlaceCamera(false);
        }

        void PlaceCamera(bool snap)
        {
            var want = BusVisual.position + BusVisual.rotation * new Vector3(0f, 7f, -15f);
            var t = Camera.transform;
            t.position = snap ? want : Vector3.Lerp(t.position, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
            t.LookAt(BusVisual.position + BusVisual.rotation * new Vector3(0f, 1.5f, 6f));
        }
    }
}
