using TerribleTransit.Contracts;
using TerribleTransit.Traffic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Extra pictures on top of the game: windscreen drops and wipers, tyre spray, lamp reflections on the wet road, the head
    /// lamps' beam, road wear and weeds, and the F3 cinematic camera. It installs itself, only reads the game, and is not there
    /// in automated runs. Nothing here changes gameplay.
    /// </summary>
    [DefaultExecutionOrder(500)]         // after the game has placed the bus and the camera
    public sealed class FxGraphics : MonoBehaviour
    {
        const int Streaks = 48;
        const float StreakReachM = 80f, SprayReachM = 60f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (DemoGame.Unattended) return;
            var go = new GameObject("FxGraphics");
            DontDestroyOnLoad(go);
            go.AddComponent<FxGraphics>();
        }

        DemoGame _game;
        CityWorld _city;
        float _search, _sprayDue;
        readonly FxWindscreen _screen = new FxWindscreen();
        readonly FxStreetWear _wear = new FxStreetWear();
        readonly FxCinematic _cinematic = new FxCinematic();
        ParticleSystem _spray;
        Mesh _quad;
        Material _head, _tail, _beam;
        readonly MeshRenderer[] _streaks = new MeshRenderer[Streaks];
        MeshRenderer _beamQuad;
        int _used;

        void LateUpdate()
        {
            _search -= Time.unscaledDeltaTime;
            if (_search <= 0f)
            {
                _search = 1f;
                if (_game == null) _game = FindAnyObjectByType<DemoGame>();
                if (_city == null) _city = FindAnyObjectByType<CityWorld>();
            }
            var bus = _game != null ? _game.BusVisual : null;
            bool shown = bus != null && !_game.InDepot && _game.Weather != null && _game.CrewWorld != null && _game.Camera != null;
            _used = 0;
            if (shown)
            {
                if (_city != null) _wear.Ensure(_city, _game);
                var look = _game.Weather.Look;
                _screen.Tick(bus, look.Rain, Time.deltaTime);
                Spray(bus, look.Wetness);
                Reflections(bus, look.Wetness, look.Night);
                _cinematic.Tick(_game, Time.unscaledDeltaTime);
            }
            else
            {
                _cinematic.Stop();
                if (_beamQuad != null) _beamQuad.enabled = false;
            }
            for (int i = _used; i < Streaks; i++) if (_streaks[i] != null) _streaks[i].enabled = false;
        }

        float GroundY(Vector3 at, float otherwise) => _city != null && _city.Plan != null ? _city.Ground.Height(at.x, at.z) : otherwise;

        // ------------------------------------------------------------ tyre spray
        void Spray(Transform bus, float wetness)
        {
            float speed = _game.View.SpeedKph / 3.6f;
            if (wetness <= 0.5f || _game.Weather.RainMaterial == null) return;
            if (_spray == null) _spray = BuildSpray(_game.Weather.RainMaterial);
            _sprayDue += Time.deltaTime * 45f;
            int drops = Mathf.Min(4, (int)_sprayDue);
            _sprayDue -= (int)_sprayDue;
            if (drops == 0) return;
            var layout = _game.CrewWorld.Layout;
            if (speed > 3f)
            {
                var carried = bus.forward * speed * 0.3f;
                for (int side = -1; side <= 1; side += 2)
                {
                    // outside the body: the rain shader hides whatever is inside the dry cabin
                    Emit(bus.TransformPoint(new Vector3(side * (layout.halfWidth - 0.25f), 0.22f, -layout.halfLength - 0.15f)), carried, speed, drops);
                    Emit(bus.TransformPoint(new Vector3(side * (layout.halfWidth + 0.18f), 0.2f, layout.halfLength * 0.4f)), carried, speed, (drops + 1) / 2);
                }
            }
            var traffic = _game.Traffic;
            if (traffic == null || traffic.Sim == null || _game.Route == null) return;
            var eye = _game.Camera.transform.position;
            foreach (var v in traffic.Sim.Vehicles)
            {
                if (v.Speed <= 4f) continue;
                var at = RouteScenery.Point(_game.Route, v.S, v.X, 0f, out var facing);
                if ((at - eye).sqrMagnitude > SprayReachM * SprayReachM) continue;
                var forward = facing * Vector3.forward * (v.Direction < 0 ? -1f : 1f);
                at -= forward * (v.Spec.Length * 0.5f + 0.1f);
                at.y = GroundY(at, at.y) + 0.22f;
                Emit(at, forward * v.Speed * 0.3f, v.Speed, drops);
            }
        }

        void Emit(Vector3 at, Vector3 carried, float speed, int drops)
        {
            float strength = Mathf.Clamp01((speed - 3f) / 9f);
            for (int i = 0; i < drops; i++)
            {
                var p = new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * 0.15f,
                    velocity = carried + Vector3.up * Random.Range(0.4f, 1.7f) + Random.insideUnitSphere * 0.8f,
                    startSize = Random.Range(0.14f, 0.3f),
                    startLifetime = Random.Range(0.35f, 0.7f),
                    startColor = new Color32(255, 255, 255, (byte)(60 + 140 * strength))
                };
                _spray.Emit(p, 1);
            }
        }

        ParticleSystem BuildSpray(Material material)
        {
            var go = new GameObject("FxSpray");
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false; main.loop = true; main.startSpeed = 0f; main.maxParticles = 900;
            main.gravityModifier = 0.45f; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission; emission.enabled = false;
            var shape = system.shape; shape.enabled = false;
            var grow = system.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            system.Play();
            return system;
        }

        // ------------------------------------------------------------ light on the road
        void Reflections(Transform bus, float wetness, float night)
        {
            if (_quad == null && !BuildGlow()) return;
            var layout = _game.CrewWorld.Layout;
            bool lamps = _game.BusArt != null && !_game.BusArt.LightsOut;
            float wet = Mathf.Clamp01((wetness - 0.3f) / 0.7f);
            float streak = wet * (0.25f + 0.75f * night);
            _head.SetColor("_Color", new Color(1f, 0.9f, 0.7f, 0.55f * streak));
            _tail.SetColor("_Color", new Color(1f, 0.08f, 0.04f, Mathf.Clamp01((0.5f + 0.4f * (_game.BusArt != null ? _game.BusArt.BrakeLight : 0f)) * streak)));
            _beam.SetColor("_Color", new Color(1f, 0.88f, 0.62f, 0.22f * night));

            var forward = bus.forward; forward.y = 0f; forward.Normalize();
            bool beam = lamps && night > 0.05f;
            _beamQuad.enabled = beam;
            if (beam)
            {
                var from = bus.TransformPoint(new Vector3(0f, 0f, layout.halfLength + 0.2f));
                from.y = GroundY(from, bus.position.y) + 0.015f;
                _beamQuad.transform.SetPositionAndRotation(from, Quaternion.LookRotation(forward));
                _beamQuad.transform.localScale = new Vector3(7f, 1f, 16f);
            }
            if (streak <= 0.02f) return;
            var eye = _game.Camera.transform.position;
            if (lamps)
                for (int side = -1; side <= 1; side += 2)
                {
                    Streak(bus.TransformPoint(new Vector3(side * (layout.halfWidth - 0.35f), 0f, layout.halfLength + 0.3f)), bus.position.y, eye, _head);
                    Streak(bus.TransformPoint(new Vector3(side * (layout.halfWidth - 0.3f), 0f, -layout.halfLength - 0.2f)), bus.position.y, eye, _tail);
                }
            var traffic = _game.Traffic;
            if (traffic == null || traffic.Sim == null || _game.Route == null) return;
            foreach (var v in traffic.Sim.Vehicles)
            {
                var at = RouteScenery.Point(_game.Route, v.S, v.X, 0f, out var facing);
                if ((at - eye).sqrMagnitude > StreakReachM * StreakReachM) continue;
                var ahead = facing * Vector3.forward * (v.Direction < 0 ? -1f : 1f);
                var half = ahead * (v.Spec.Length * 0.5f + 0.25f);
                Streak(at + half, at.y, eye, _head);
                Streak(at - half, at.y, eye, _tail);
            }
        }

        // a reflection stretches from under the lamp towards whoever looks
        void Streak(Vector3 foot, float otherwise, Vector3 eye, Material material)
        {
            if (_used >= Streaks) return;
            foot.y = GroundY(foot, otherwise) + 0.012f;
            var to = eye - foot; to.y = 0f;
            float distance = to.magnitude;
            if (distance < 2f) return;
            var r = _streaks[_used] != null ? _streaks[_used] : _streaks[_used] = Quad("FxStreak");
            _used++;
            r.enabled = true;
            r.sharedMaterial = material;
            r.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(to / distance));
            r.transform.localScale = new Vector3(0.55f, 1f, Mathf.Min(7f, distance * 0.7f));
        }

        bool BuildGlow()
        {
            var shader = Resources.Load<Shader>("TTFxGlow");
            if (shader == null) return false;
            _quad = new Mesh { name = "FxQuad", hideFlags = HideFlags.HideAndDontSave };
            _quad.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 0f, 1f), new Vector3(-0.5f, 0f, 1f) };
            _quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            _quad.triangles = new[] { 0, 3, 2, 0, 2, 1 };
            _head = new Material(shader); _tail = new Material(shader); _beam = new Material(shader);
            _beam.SetFloat("_Cone", 1f);
            _beamQuad = Quad("FxBeam");
            _beamQuad.sharedMaterial = _beam;
            _beamQuad.enabled = false;
            return true;
        }

        MeshRenderer Quad(string name)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = _quad;
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        void OnGUI() => _cinematic.DrawBars();

        void OnDestroy()
        {
            _cinematic.Stop();
            _screen.Dispose();
            _wear.Dispose();
            Destroy(_quad); Destroy(_head); Destroy(_tail); Destroy(_beam);
        }
    }
}
