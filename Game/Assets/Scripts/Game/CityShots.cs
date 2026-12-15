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

        struct View { public string Name; public Vector3 From, To; public float Fov, Ortho; public bool NoShafts; }

        static View V(string name, float x, float y, float z, float tx, float ty, float tz, float fov = 55f) =>
            new View { Name = name, From = new Vector3(x, y, z), To = new Vector3(tx, ty, tz), Fov = fov };

        View Street(string name, float distance)
        {
            var from = RouteScenery.Point(Game.Route, distance, 0f, 2.6f, out _);
            var to = RouteScenery.Point(Game.Route, distance + 60f, 0f, 4f, out _);
            return new View { Name = name, From = from, To = to, Fov = 65f };
        }

        /// <summary>A landmark from in front and a little to one side, far enough back to hold all of it.</summary>
        void Landmark(List<View> views, string name, Family family, float back = 1f)
        {
            foreach (var b in World.Plan.Buildings)
            {
                if (!b.Landmark || b.Family != family) continue;
                var centre = new Vector3((float)b.Footprint.Center.X, 0f, (float)b.Footprint.Center.Z);
                var front = -new Vector3((float)b.Footprint.AxisZ.X, 0f, (float)b.Footprint.AxisZ.Z);
                var side = new Vector3((float)b.Footprint.AxisX.X, 0f, (float)b.Footprint.AxisX.Z);
                float height = (float)b.Height, distance = Mathf.Max((float)b.Footprint.Width, height * 1.2f) * 0.9f * back;
                views.Add(new View
                {
                    // High enough to look over the four- and five-storey houses round the square.
                    Name = name, From = centre + front * ((float)b.Footprint.Depth * 0.5f + distance) + side * distance * 0.35f + Vector3.up * Mathf.Max(height * 0.8f + 8f, 28f),
                    To = centre + Vector3.up * height * 0.35f, Fov = 58f
                });
                return;
            }
        }

        /// <summary>
        /// How far a camera can move from start along a direction before it would stand inside a building (where
        /// back-face culling leaves only floating trim), up to the wanted distance.
        /// </summary>
        float Free(Vector3 start, Vector3 direction, float wanted)
        {
            float clear = 0f;
            for (float d = 0f; d <= wanted; d += 0.5f)
            {
                var p = start + direction * d;
                var at = new P2(p.x, p.z);
                foreach (var b in World.Plan.Buildings)
                    if (p.y < b.Height && Math.Abs(P2.Dot(at - b.Footprint.Center, b.Footprint.AxisX)) <= b.Footprint.Width * 0.5 + 0.6
                        && Math.Abs(P2.Dot(at - b.Footprint.Center, b.Footprint.AxisZ)) <= b.Footprint.Depth * 0.5 + 0.6) return clear;
                clear = d;
            }
            return wanted;
        }

        /// <summary>Close to one generated building of a family near the route, from the front or the back.</summary>
        void Facade(List<View> views, string name, bool rear, params Family[] families)
        {
            BuildingSpec best = null;
            double score = double.MaxValue;
            foreach (var b in World.Plan.Buildings)
            {
                if (b.Landmark || b.Prefab != null || Array.IndexOf(families, b.Family) < 0) continue;
                double d = Math.Abs(b.Footprint.Center.X - 120) + Math.Abs(b.Footprint.Center.Z - 700) * 0.5;
                if (d < score) { score = d; best = b; }
            }
            if (best == null) return;
            var centre = new Vector3((float)best.Footprint.Center.X, 0f, (float)best.Footprint.Center.Z);
            var out_ = new Vector3((float)best.Footprint.AxisZ.X, 0f, (float)best.Footprint.AxisZ.Z) * (rear ? 1f : -1f);
            var side = new Vector3((float)best.Footprint.AxisX.X, 0f, (float)best.Footprint.AxisX.Z);
            float height = (float)Math.Min(best.Height, 18.0);
            var wall = centre + out_ * ((float)best.Footprint.Depth * 0.5f);
            float back = Free(wall + out_ + Vector3.up * (height * 0.55f), out_, 10f) + 1f;
            views.Add(new View
            {
                Name = name, From = wall + out_ * back + side * (back * 0.45f) + Vector3.up * (height * 0.55f),
                // A narrow back yard needs a wider lens to hold the same wall.
                To = wall + Vector3.up * (height * 0.45f), Fov = back < 8f ? 80f : 60f
            });
        }

        /// <summary>The expansion's views: land use, monuments, stops, facades, sky.</summary>
        void Expansion(List<View> views)
        {
            // Commerce, bus transport and the woods inside the city.
            views.Add(V("retail_park", 705f, 75f, 640f, 862f, 0f, 775f, 60f));
            views.Add(V("business_park", 360f, 80f, 470f, 540f, 0f, 310f, 60f));
            views.Add(V("bus_station", 14f, 32f, 168f, -52f, 0f, 228f, 60f));
            views.Add(V("bus_depot", -10f, 58f, -130f, -105f, 0f, 20f, 60f));
            views.Add(V("forest_city", -430f, 150f, 1800f, 40f, 0f, 2010f, 60f));
            views.Add(V("forest_city_ground", -60f, 2.6f, 1958f, 40f, 5f, 2010f, 68f));
            views.Add(V("green_belt", -430f, 90f, 1250f, -200f, 0f, 1410f, 60f));
            views.Add(V("aerial_far", -900f, 750f, -500f, 200f, 0f, 950f, 55f));
            views.Add(V("aerial_industry", -120f, 300f, -640f, 220f, 0f, -80f));
            views.Add(V("park_central", 190f, 170f, 940f, 440f, 0f, 1290f));
            views.Add(V("park_central_street", 327f, 3.4f, 1127f, 430f, 4f, 1235f, 65f));
            views.Add(V("park_riverside", -450f, 90f, 560f, -330f, 0f, 760f));
            views.Add(V("park_botanical", 40f, 75f, 1400f, 220f, 0f, 1570f));
            views.Add(V("park_sports", 420f, 120f, 1390f, 660f, 0f, 1640f));
            views.Add(V("forest_edge", -450f, 130f, 1800f, -1050f, 70f, 2250f));
            views.Add(V("forest_ground", -900f, 32f, 2200f, -1100f, 75f, 2450f, 65f));
            views.Add(V("industry_logistics", 250f, 30f, -350f, 420f, 0f, -120f));
            views.Add(V("industry_rail", 520f, 22f, -90f, 700f, 0f, 60f));
            views.Add(V("industry_heavy", -470f, 55f, -230f, -300f, 8f, -40f));
            views.Add(V("skyline_historic", 40f, 55f, 650f, -110f, 30f, 300f));
            views.Add(V("night_sky", -40f, 9f, 603f, 130f, 80f, 790f, 75f));
            Landmark(views, "lm_cathedral", Family.Cathedral);
            Landmark(views, "lm_station", Family.RailwayStation);
            Landmark(views, "lm_townhall", Family.TownHall);
            Landmark(views, "lm_stadium", Family.Stadium, 0.9f);
            Landmark(views, "lm_museum", Family.Museum);
            Landmark(views, "lm_library", Family.Library);
            Landmark(views, "lm_market", Family.MarketHall);
            Landmark(views, "lm_university", Family.University);
            Landmark(views, "lm_conservatory", Family.Conservatory);
            Landmark(views, "lm_exhibition", Family.ExhibitionCentre, 0.55f);
            Landmark(views, "lm_watertower", Family.WaterTower, 1.3f);
            Landmark(views, "lm_fountain", Family.Fountain, 1.6f);
            Landmark(views, "lm_opera", Family.OperaHouse);
            views.Add(Street("approach_bridge", 520f));
            views.Add(Street("approach_park", 1040f));
            views.Add(Street("route_park", 1190f));
            Facade(views, "facade_historic", false, Family.HistoricHouse, Family.ArtNouveau);
            Facade(views, "facade_residential", false, Family.PerimeterBlock, Family.Townhouse);
            Facade(views, "facade_commercial", false, Family.Commercial);
            Facade(views, "facade_industrial", false, Family.Warehouse, Family.Factory);
            Facade(views, "facade_front", false, Family.Townhouse);
            Facade(views, "facade_rear", true, Family.Townhouse);
            // Stops that a monument gives its name to, seen from the road.
            var stops = new List<float>(Game.Stops); stops.Sort();
            foreach (var mark in World.Plan.Landmarks)
            {
                if (mark.Stop < 0 || mark.Stop >= stops.Count) continue;
                // Standing in the road by the stop, the flag at one side and the monument down its sightline.
                var at = RouteScenery.Point(Game.Route, stops[mark.Stop], 0f, 3f, out _);
                var to = new Vector3((float)mark.At.X, 12f, (float)mark.At.Z);
                var back = new Vector3(at.x - to.x, 0f, at.z - to.z).normalized;
                var eye = at + Vector3.up * 1.5f;
                views.Add(new View { Name = "stop_" + mark.Family.ToString().ToLowerInvariant(), From = eye + back * Free(eye, back, 13f), To = to, Fov = 68f });
            }
            // Into the sun, from the park side, for the light shafts.
            if (RenderSettings.sun != null)
            {
                var toSun = -RenderSettings.sun.transform.forward;
                var flat = new Vector3(toSun.x, 0f, toSun.z).normalized;
                var at = new Vector3(330f, 24f, 1200f);
                views.Add(new View { Name = "sun_rays", From = at, To = at + flat * 100f + Vector3.up * 18f, Fov = 70f });
                // And with the cathedral standing in front of the sun, so its towers cut the light into beams.
                foreach (var b in World.Plan.Buildings)
                    if (b.Landmark && b.Family == Family.Cathedral)
                    {
                        var from = new Vector3((float)b.Footprint.Center.X, 14f, (float)b.Footprint.Center.Z) - flat * 110f + Vector3.Cross(Vector3.up, flat) * 9f;
                        views.Add(new View { Name = "sun_rays_cathedral", From = from, To = from + flat * 100f + Vector3.up * 20f, Fov = 60f });
                        // The same view without the shafts, to see what they add.
                        views.Add(new View { Name = "sun_rays_cathedral_off", From = from, To = from + flat * 100f + Vector3.up * 20f, Fov = 60f, NoShafts = true });
                    }
            }
        }

        /// <summary>A view from in front of the sign of this kind nearest to the start of the route.</summary>
        void Near(List<View> views, string name, SignKind kind, float distance)
        {
            SignSpec best = null;
            foreach (var s in World.Signs)
                if (s.Kind == kind && (kind != SignKind.ShopFront || s.Parts != null) && (best == null || s.At.X * s.At.X + s.At.Z * s.At.Z < best.At.X * best.At.X + best.At.Z * best.At.Z)) best = s;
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
                V("street_industrial", -182f, 3f, -160f, -190f, 4f, -60f),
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
            Near(views, "sign_wayfinder", SignKind.Wayfinder, 5f);
            Expansion(views);
            views.Add(Street("relief_street_a", 300f)); views.Add(Street("relief_street_b", 900f));
            var only = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(only, "-ttCityViews");              // -ttCityViews a,b,c: only these views (the long list takes minutes)
            if (at >= 0 && at + 1 < only.Length) { var keep = new HashSet<string>(only[at + 1].Split(',')); views.RemoveAll(v => !keep.Contains(v.Name)); }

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
                if (Game.Weather != null) { Game.Weather.SunShafts = !v.NoShafts; Game.Weather.Target = camera; Game.Weather.Prewarm(camera); }
                for (int i = 0; i < 4; i++) yield return null;
                yield return Capture(v.Name);
            }

            if (Game.Weather != null) { Game.Weather.SunShafts = true; Game.Weather.Target = Game.Camera; Game.Weather.Prewarm(Game.Camera); Game.Weather.Resume(); }
            Destroy(camera.gameObject);
            World.Target = Game.Camera; Game.Camera.enabled = true; RenderSettings.fog = fog;
            _hidden = null;
            foreach (var c in canvases) if (c != null) c.enabled = true;
            Game.SetFirstPerson(false);          // first person is the default view; this shot is the chase camera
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
