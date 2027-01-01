using System.Collections.Generic;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// F3 steps through film shots of the bus (circling, from the roadside, low beside the front wheel, from above) and back
    /// to the game's camera. The screen's panels are hidden meanwhile, captions stay. Opening a menu ends it. Driving goes on.
    /// </summary>
    public sealed class FxCinematic
    {
        const KeyCode Key = KeyCode.F3;
        const int Shots = 4;

        int _shot;                  // 0: off
        float _angle, _rescan;
        Vector3 _stand;
        bool _placed;
        readonly List<Canvas> _hidden = new List<Canvas>();

        public void Tick(DemoGame game, float dt)
        {
            if (game.Menu != null && game.Menu.Open) { Stop(); return; }
            if (!game.HandsOff && Input.GetKeyDown(Key))
            {
                _shot = (_shot + 1) % (Shots + 1);
                _placed = false; _angle = 30f;
                if (_shot == 0) Stop();
            }
            if (_shot == 0) return;
            Hide(dt);

            var bus = game.BusVisual;
            var forward = bus.forward; forward.y = 0f; forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward);
            var layout = game.CrewWorld.Layout;
            Vector3 eye, target = bus.position + Vector3.up * 1.6f;
            float fov;
            switch (_shot)
            {
                case 1:
                    _angle += 12f * dt;
                    eye = bus.position + Quaternion.Euler(0f, _angle, 0f) * forward * 17f + Vector3.up * 4.5f;
                    fov = 45f;
                    break;
                case 2:
                    // the camera stands on the pavement and watches the bus come and go, then moves on ahead
                    if (!_placed || (_stand - bus.position).sqrMagnitude > 42f * 42f)
                    {
                        _stand = bus.position + forward * 32f + right * 5.5f + Vector3.up * 1.7f;
                        _placed = true;
                    }
                    eye = _stand;
                    fov = 40f;
                    break;
                case 3:
                    eye = bus.TransformPoint(new Vector3(-(layout.halfWidth + 1.9f), 0.65f, layout.halfLength + 3.2f));
                    target = bus.TransformPoint(new Vector3(0f, 1.3f, layout.halfLength * 0.3f));
                    fov = 50f;
                    break;
                default:
                    eye = bus.position - forward * 20f + Vector3.up * 30f;
                    target = bus.position + forward * 6f;
                    fov = 50f;
                    break;
            }
            var camera = game.Camera;
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
            camera.fieldOfView = fov;                // the game puts its own lens back every frame
            camera.nearClipPlane = 0.3f;
        }

        void Hide(float dt)
        {
            _rescan -= dt;
            if (_rescan <= 0f)
            {
                _rescan = 0.5f;
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (c.enabled && c.renderMode != RenderMode.WorldSpace && c.name != "Captions" && !_hidden.Contains(c)) _hidden.Add(c);
            }
            foreach (var c in _hidden) if (c != null) c.enabled = false;
        }

        public void Stop()
        {
            _shot = 0; _rescan = 0f;
            foreach (var c in _hidden) if (c != null) c.enabled = true;
            _hidden.Clear();
        }

        public void DrawBars()
        {
            if (_shot == 0) return;
            float h = Screen.height * 0.09f;
            var before = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, Screen.height - h, Screen.width, h), Texture2D.whiteTexture);
            GUI.color = before;
        }
    }
}
