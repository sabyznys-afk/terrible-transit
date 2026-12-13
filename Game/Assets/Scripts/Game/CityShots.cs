using System;
using System.Collections;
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

        IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            Application.runInBackground = true;
            yield return new WaitForSeconds(2f);
            var views = new[]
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
            };

            Game.Camera.enabled = false;
            var camera = new GameObject("ShotCamera", typeof(Camera)).GetComponent<Camera>();
            camera.CopyFrom(Game.Camera); camera.enabled = true; camera.farClipPlane = 4000f; camera.depth = 10f;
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
                World.Refresh(v.Ortho > 0f ? new Vector3(v.From.x, v.From.y, -3000f) : v.From, int.MaxValue);
                for (int i = 0; i < 4; i++) yield return null;
                yield return Capture(v.Name);
            }

            Destroy(camera.gameObject);
            World.Target = Game.Camera; Game.Camera.enabled = true; RenderSettings.fog = fog;
            _hidden = null;
            foreach (var c in canvases) if (c != null) c.enabled = true;
            World.Refresh(Game.Camera.transform.position, int.MaxValue);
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
