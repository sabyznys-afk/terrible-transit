using System;
using System.Collections;
using System.Collections.Generic;
using TerribleTransit.CityGen;
using TerribleTransit.WN;
using System.IO;
using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>Documentation captures from the built game: -ttCityShots folder. Fixed viewpoints, then quits.</summary>
    public sealed class CityShots : MonoBehaviour
    {
        public DemoGame Game; public CityWorld World; public string Folder;

        public static string RequestedFolder()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-ttCityShots");
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        struct View { public string Name; public Vector3 From, To; public float Fov, Ortho; }

        static View V(string name, float x, float y, float z, float tx, float ty, float tz, float fov = 55f) =>
            new View { Name = name, From = new Vector3(x, y, z), To = new Vector3(tx, ty, tz), Fov = fov };

        View Street(string name, float distance)
        {
            var from = RouteScenery.Point(Game.Route, distance, 0f, 2.6f, out _);
            var to = RouteScenery.Point(Game.Route, distance + 60f, 0f, 4f, out _);
            return new View { Name = name, From = from, To = to, Fov = 65f };
        }

        /// <summary>A view from in front of the sign of this kind nearest to the start of the route.</summary>
        void Near(List<View> views, string name, SignKind kind, float distance)
        {
            SignSpec best = null;
            foreach (var s in World.Signs)
                if (s.Kind == kind && (best == null || s.At.X * s.At.X + s.At.Z * s.At.Z < best.At.X * best.At.X + best.At.Z * best.At.Z)) best = s;
            if (best == null) return;
            var at = new Vector3((float)best.At.X, (float)(best.BaseY + best.Bottom) + best.Height * 0.5f, (float)best.At.Z);
            var face = new Vector3((float)best.Facing.X, 0f, (float)best.Facing.Z);
            views.Add(new View { Name = name, From = at + face * distance + Vector3.up * 0.3f, To = at, Fov = 50f });
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            Application.runInBackground = true;
            yield return new WaitForSeconds(2f);
            var views = new List<View>
            {
                new View { Name = "aerial_masterplan", From = new Vector3(150f, 1700f, 875f), To = new Vector3(150f, 0f, 875f), Ortho = 1250f, Fov = 55f },
                V("aerial_oblique", -650f, 430f, -250f, 200f, 0f, 800f),
                V("skyline_from_river", -260f, 42f, 420f, 330f, 45f, 880f),
                V("skyline_from_north", 120f, 90f, 1620f, 320f, 40f, 850f),
                V("district_historic", -260f, 60f, 190f, -60f, 6f, 390f),
                V("district_commercial", -160f, 55f, 690f, 40f, 6f, 830f),
                V("district_business", 215f, 70f, 640f, 450f, 40f, 880f),
                V("district_residential", -300f, 60f, 1070f, -110f, 0f, 1260f),
                V("district_suburban", 160f, 45f, 1500f, 420f, 0f, 1700f),
                V("district_industrial", -360f, 60f, -260f, -130f, 5f, -60f),
                V("district_waterfront", -340f, 28f, 570f, -60f, 4f, 615f),
                Street("street_historic", 330f), Street("street_bridge", 560f), Street("street_exchange", 880f), Street("street_north", 1320f),
                Street("street_start", 40f), Street("street_residential", 1150f),
                V("street_industrial", -215f, 3f, -110f, -150f, 4f, -60f),
                V("horizon_south", 120f, 130f, 1500f, 0f, 60f, -600f),
                V("horizon_west", 500f, 90f, 700f, -900f, 50f, 700f),
            };
            if (Game.Stops.Count > 1)
                for (int i = 0; i < 2; i++)
                {
                    float s = Game.Stops[i * 4 % Game.Stops.Count];
                    var from = RouteScenery.Point(Game.Route, s - 6f, 0.5f, 2.4f, out _);
                    var to = RouteScenery.Point(Game.Route, s + 4f, 6f, 1.8f, out _);
                    views.Add(new View { Name = "bus_stop_" + i, From = from, To = to, Fov = 60f });
                }
            Near(views, "sign_route_board", SignKind.RouteBoard, 4f);
            Near(views, "sign_street_name", SignKind.StreetName, 3.5f);
            Near(views, "sign_road", SignKind.PedestrianCrossing, 6f);
            Near(views, "sign_direction", SignKind.Direction, 9f);
            Near(views, "sign_shop", SignKind.ShopFront, 8f);

            Game.Camera.enabled = false;
            var camera = new GameObject("ShotCamera", typeof(Camera)).GetComponent<Camera>();
            camera.CopyFrom(Game.Camera); camera.enabled = true; camera.depth = 10f;
            ToyboxWeather.MatchPost(Game.Camera, camera);
            var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            _hidden = canvases;
            World.Target = camera;
            bool fog = RenderSettings.fog;

            foreach (var v in views)
            {
                camera.transform.position = v.From;
                camera.transform.rotation = v.Ortho > 0f ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.LookRotation(v.To - v.From);
                camera.orthographic = v.Ortho > 0f; camera.orthographicSize = v.Ortho; camera.fieldOfView = v.Fov;
                RenderSettings.fog = v.Ortho <= 0f && fog;
                // From high up the whole city is in view: draw it as a player would see it from there.
                World.Refresh(v.Ortho > 0f ? new Vector3(v.From.x, v.From.y, -3000f) : v.From, true);
                if (Game.Weather != null) { Game.Weather.Target = camera; Game.Weather.Prewarm(camera); }
                for (int i = 0; i < 4; i++) yield return null;
                yield return Capture(v.Name);
            }

            if (Game.Weather != null) { Game.Weather.Target = Game.Camera; Game.Weather.Prewarm(Game.Camera); Game.Weather.Resume(); }
            Destroy(camera.gameObject);
            World.Target = Game.Camera; Game.Camera.enabled = true; RenderSettings.fog = fog;
            _hidden = null;
            foreach (var c in canvases) if (c != null) c.enabled = true;
            World.Refresh(Game.Camera.transform.position, true);
            for (int i = 0; i < 4; i++) yield return null;
            yield return Capture("game_chase_camera");
            Game.SetFirstPerson(true);
            for (int i = 0; i < 6; i++) yield return null;
            yield return Capture("game_first_person");
            Debug.Log("ttCityShots done");
            Application.Quit();
        }

        /// <summary>Canvases kept off for the scenery views; the game's own HUD code switches them on again each frame.</summary>
        Canvas[] _hidden;

        void LateUpdate()
        {
            if (_hidden == null) return;
            foreach (var c in _hidden) if (c != null) c.enabled = false;
        }

        IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            var image = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG());
            Destroy(image);
        }
    }
}
