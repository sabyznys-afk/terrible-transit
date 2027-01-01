using System.Collections.Generic;
using TerribleTransit.CityGen;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Developer fly camera for looking over the city: F11 in any build but the demo. While it is on, the game's keys, pad
    /// and mouse look are ignored, the camera is free, and the game's own screens are hidden. Turning it off puts all of
    /// that back.
    /// </summary>
    [DefaultExecutionOrder(10000)]          // after the game, the depot, the title screen and the weather have had their say
    public sealed class SpectatorCamera : MonoBehaviour
    {
        public const KeyCode ToggleKey = KeyCode.F11;
        const float StartSpeed = 25f, MinSpeed = 3f, MaxSpeed = 400f, FastFactor = 4f, Sensitivity = 3f, Fov = 70f;
        // a display nothing is connected to: unlike canvas.enabled, no HUD sets it back while flying
        const int NoDisplay = 7;
        static readonly int AirNear = Shader.PropertyToID("_TT_AirNear");

        DemoGame _game;
        Camera _camera;
        Vector3 _position, _positionWas;
        Quaternion _rotationWas;
        float _yaw, _pitch, _speed = StartSpeed;
        float _farWas, _nearWas, _fovWas, _timeWas, _scan;
        bool _frozen, _fogOff, _fogWas, _textHidden, _handsWas, _depotCameraWas;
        int _district = -1;
        readonly Dictionary<Canvas, int> _hidden = new Dictionary<Canvas, int>();
        GUIStyle _style;

        public bool Flying { get; private set; }

#if !TT_DEMO
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var go = new GameObject("SpectatorCamera", typeof(SpectatorCamera));
            DontDestroyOnLoad(go);
        }
#endif

        void Awake() => useGUILayout = false;           // OnGUI only draws a box: no layout pass, no per-frame garbage

        void LateUpdate()
        {
            if (Input.GetKeyDown(ToggleKey)) Toggle();
            if (!Flying) return;
            // Esc on release: on press, the menu would find the key still held the moment it listens again
            if (Input.GetKeyUp(KeyCode.Escape) || _camera == null || _game == null) { Leave(); return; }

            if (Input.GetKeyDown(KeyCode.P)) Freeze(!_frozen);
            if (Input.GetKeyDown(KeyCode.G)) ClearAir(!_fogOff);
            if (Input.GetKeyDown(KeyCode.H)) _textHidden = !_textHidden;
            if (Input.GetKeyDown(KeyCode.PageDown)) NextDistrict(1);
            if (Input.GetKeyDown(KeyCode.PageUp)) NextDistrict(-1);
            if (Input.GetKeyDown(KeyCode.Home)) Overview();

            _yaw += Input.GetAxisRaw("Mouse X") * Sensitivity;
            _pitch = Mathf.Clamp(_pitch - Input.GetAxisRaw("Mouse Y") * Sensitivity, -89f, 89f);
            float wheel = Input.mouseScrollDelta.y;
            if (wheel != 0f) _speed = Mathf.Clamp(_speed * Mathf.Pow(1.25f, wheel), MinSpeed, MaxSpeed);

            var look = Quaternion.Euler(_pitch, _yaw, 0f);
            var way = look * new Vector3(Axis(KeyCode.D, KeyCode.A), 0f, Axis(KeyCode.W, KeyCode.S));
            way.y += Axis(KeyCode.Space, KeyCode.LeftControl) + Axis(KeyCode.E, KeyCode.Q);
            float fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? FastFactor : 1f;
            // unscaled: the camera flies at the same pace while time is frozen
            _position += Vector3.ClampMagnitude(way, 1f) * (_speed * fast * Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            _position.y = Mathf.Max(_position.y, 0.6f);

            ShowCity();
            _scan -= Time.unscaledDeltaTime;
            if (_scan <= 0f) HideScreens();                 // a screen made since the last look is hidden too
            if (_fogOff)
            {
                RenderSettings.fog = false;
                var air = Shader.GetGlobalVector(AirNear); air.w = 0f; Shader.SetGlobalVector(AirNear, air);
            }
            // the game sets the lens every frame, so this does too
            _camera.fieldOfView = Fov;
            _camera.nearClipPlane = DemoGame.ChaseNear;
            _camera.farClipPlane = DemoGame.FarPlaneM;
            _camera.transform.SetPositionAndRotation(_position, look);
            if (Application.isFocused && !Application.isBatchMode) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        static float Axis(KeyCode plus, KeyCode minus) => (Input.GetKey(plus) ? 1f : 0f) - (Input.GetKey(minus) ? 1f : 0f);

        /// <summary>What F11 does.</summary>
        public void Toggle()
        {
            if (Flying) Leave(); else Enter();
        }

        void Enter()
        {
            _game = FindAnyObjectByType<DemoGame>();
            _camera = _game != null ? _game.Camera : null;
            if (_camera == null) return;
            _depotCameraWas = _game.Depot != null && _game.Depot.FreeCamera;
            ShowCity();                                     // before the lens is noted: the depot shortens the far plane
            var at = _camera.transform;
            _position = _positionWas = at.position;
            _rotationWas = at.rotation;
            _yaw = at.eulerAngles.y;
            _pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, at.eulerAngles.x), -89f, 89f);
            _farWas = _camera.farClipPlane; _nearWas = _camera.nearClipPlane; _fovWas = _camera.fieldOfView;
            _handsWas = _game.HandsOff;
            _game.HandsOff = true;                          // no mouse look for the player's figure while the mouse flies
            GameKeys.Captured = true;
            HideScreens();
            Flying = true;
        }

        void Leave()
        {
            if (!Flying) return;
            Flying = false;
            GameKeys.Captured = false;
            Freeze(false);
            if (_fogOff) ClearAir(false);
            foreach (var screen in _hidden) if (screen.Key != null) screen.Key.targetDisplay = screen.Value;
            _hidden.Clear();
            if (_camera != null)
            {
                _camera.farClipPlane = _farWas; _camera.nearClipPlane = _nearWas; _camera.fieldOfView = _fovWas;
                _camera.transform.SetPositionAndRotation(_positionWas, _rotationWas);
            }
            if (_game != null)
            {
                _game.HandsOff = _handsWas;
                var depot = _game.Depot;
                if (depot != null) depot.FreeCamera = _depotCameraWas;
                if (_game.InDepot && depot.Hall != null)
                    depot.Hall.SetIndoor(true, _game.Weather, _game.Clouds, _game.City != null ? _game.City.gameObject : null, _game.Camera);
            }
            Cursor.lockState = CursorLockMode.None;         // the game takes the cursor again next frame if it wants it
            Cursor.visible = true;
        }

        void OnDisable() => Leave();

        // the depot hides the city and keeps placing the camera: both are put aside while flying
        void ShowCity()
        {
            if (!_game.InDepot) return;
            _game.Depot.FreeCamera = true;
            if (_game.Depot.Hall != null) _game.Depot.Hall.SetIndoor(false, null, null, null, null);
        }

        // world-space canvases are part of the scenery and stay
        void HideScreens()
        {
            _scan = 0.5f;
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (canvas.renderMode == RenderMode.ScreenSpaceOverlay && canvas.targetDisplay != NoDisplay)
                {
                    _hidden[canvas] = canvas.targetDisplay;
                    canvas.targetDisplay = NoDisplay;
                }
        }

        /// <summary>Stops the city (traffic, people, the bus) so a place can be looked at; refused for a networked crew.</summary>
        public void Freeze(bool on)
        {
            if (on == _frozen || (on && (!Flying || _game == null || _game.Link != null))) return;
            if (on) { _timeWas = Time.timeScale; Time.timeScale = 0f; }
            else if (Time.timeScale == 0f) Time.timeScale = _timeWas;
            _frozen = on;
        }

        // Unity's fog and the weather's own haze; the weather writes its haze again every frame once this is off
        void ClearAir(bool on)
        {
            if (on) _fogWas = RenderSettings.fog;
            else
            {
                RenderSettings.fog = _fogWas;
                if (_game != null && _game.Weather != null) _game.Weather.PushGlobals();
            }
            _fogOff = on;
        }

        /// <summary>Where the fly camera is and which way it looks; takes effect while flying.</summary>
        public void LookFrom(Vector3 position, float yaw, float pitch)
        {
            _position = position; _yaw = yaw; _pitch = Mathf.Clamp(pitch, -89f, 89f);
        }

        Masterplan Map => _game != null && _game.City != null ? _game.City.Plan?.Masterplan : null;

        void NextDistrict(int step)
        {
            var map = Map;
            if (map == null || map.Districts.Count == 0) return;
            int n = map.Districts.Count;
            _district = _district < 0 ? (step > 0 ? 0 : n - 1) : (_district + step + n) % n;
            var d = map.Districts[_district];
            LookFrom(new Vector3((float)(d.X0 + d.X1) * 0.5f, 90f, (float)(d.Z0 + d.Z1) * 0.5f - 130f), 0f, 33f);
        }

        void Overview()
        {
            var map = Map;
            if (map == null) return;
            LookFrom(new Vector3((float)(map.MinX + map.MaxX) * 0.5f, 1100f, (float)map.MinZ - 300f), 0f, 45f);
        }

        void OnGUI()
        {
            if (!Flying || _textHidden) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.box) { fontSize = 15, alignment = TextAnchor.UpperLeft, padding = new RectOffset(10, 10, 8, 8) };
            var map = Map;
            var where = map != null ? map.DistrictAt(new P2(_position.x, _position.z)).Name : "-";
            var text = $"SPECTATOR   {where}   x {_position.x:0}  z {_position.z:0}  výška {_position.y:0} m   rychlost {_speed:0} m/s{(_frozen ? "   ČAS STOJÍ" : "")}\n" +
                       "WASD let · myš rozhled · mezerník/E nahoru · Ctrl/Q dolů · Shift rychle · kolečko rychlost\n" +
                       "PgUp/PgDn čtvrti · Home celé město · P zastavit čas · G mlha · H skrýt text · F11/Esc zpět";
            GUI.Box(new Rect(10, 10, 640, 78), text, _style);
        }
    }
}
