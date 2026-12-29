using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.WN
{
    /// <summary>
    /// Clouds as low-poly meshes (made in Blender, Art/WN/Clouds) that drift over a ring around the viewer. Retired: the
    /// faceted shapes looked artificial next to the clouds TerribleTransit/ToyboxSky paints, and two layers at once read
    /// worse still, so the painted sky is the only one now and <see cref="Create"/> makes nothing. The type stays for the
    /// game and depot code that holds a reference and already copes with none.
    /// </summary>
    public sealed class ToyboxClouds : MonoBehaviour
    {
        public ToyboxWeather Weather;
        public Transform Follow;
        public int Count = 34;
        /// <summary>Half-width of the square the clouds live in around the viewer, metres.</summary>
        public float Extent = 2600f;
        public float MinHeight = 480f, MaxHeight = 760f;
        /// <summary>Wind speed in m/s (assumed; the shapes are huge, so this reads as slow).</summary>
        public float Wind = 4f;
        public Vector2 WindDirection = new Vector2(0.8f, 0.6f);

        sealed class Cloud { public Transform T; public Vector2 Home; public float Height; }
        readonly List<Cloud> _clouds = new List<Cloud>();
        Material _material;
        Vector2 _travel; Color _tint; float _shade = -1f;
        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor"), IdShade = Shader.PropertyToID("_Shade");

        public int Visible { get; private set; }
        public int Total => _clouds.Count;

        /// <summary>Whether the mesh cloud layer is made at all. False: the sky shader's clouds are the only ones.</summary>
        public static bool MeshLayer = false;

        /// <summary>
        /// Builds the cloud layer from the meshes in Resources/Clouds; null when <see cref="MeshLayer"/> is off (the
        /// default) or the meshes are not in this build.
        /// </summary>
        public static ToyboxClouds Create(Transform parent, ToyboxWeather weather, Transform follow)
        {
            if (!MeshLayer) return null;
            var meshes = Resources.LoadAll<GameObject>("Clouds");
            var material = Resources.Load<Material>("Clouds/TT_Cloud");
            if (meshes.Length == 0 || material == null) { Debug.LogWarning("clouds: Resources/Clouds is not in this build"); return null; }
            var go = new GameObject("Clouds");
            go.transform.SetParent(parent, false);
            var layer = go.AddComponent<ToyboxClouds>();
            layer.Weather = weather; layer.Follow = follow;
            layer.Build(meshes, material);
            return layer;
        }

        public void Build(GameObject[] meshes, Material material)
        {
            _material = new Material(material);
            var rng = new System.Random(20261215);
            for (var i = 0; i < Count; i++)
            {
                var prefab = meshes[i % meshes.Length];
                var instance = Instantiate(prefab, transform);
                instance.name = "cloud_" + i;
                var scale = 3.2f + (float)rng.NextDouble() * 3.4f;
                if (prefab.name.EndsWith("7") || prefab.name.EndsWith("8")) scale *= 1.6f;        // the flat slabs are wider
                instance.transform.localScale = new Vector3(scale * (rng.Next(2) == 0 ? 1f : -1f), scale * (0.8f + 0.5f * (float)rng.NextDouble()), scale);
                instance.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                foreach (var r in instance.GetComponentsInChildren<Renderer>())
                {
                    r.sharedMaterial = _material;
                    r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                _clouds.Add(new Cloud
                {
                    T = instance.transform,
                    Home = new Vector2(((float)rng.NextDouble() * 2f - 1f) * Extent, ((float)rng.NextDouble() * 2f - 1f) * Extent),
                    Height = Mathf.Lerp(MinHeight, MaxHeight, (float)rng.NextDouble()),
                });
            }
        }

        void OnDestroy() { if (_material != null) Destroy(_material); }

        static float Wrap(float v, float half) => Mathf.Repeat(v + half, 2f * half) - half;

        void LateUpdate()
        {
            var eye = Follow != null ? Follow : Camera.main != null ? Camera.main.transform : null;
            if (eye == null || _clouds.Count == 0) return;
            _travel += WindDirection.normalized * Wind * Time.deltaTime;
            var centre = new Vector2(eye.position.x, eye.position.z);
            var look = Weather != null ? Weather.Look : null;
            // overcast skies show most of the clouds, a clear one a few
            var cover = look != null ? Mathf.Clamp01(0.2f + look.Clouds * 0.85f) : 0.5f;
            Visible = Mathf.RoundToInt(cover * _clouds.Count);
            for (var i = 0; i < _clouds.Count; i++)
            {
                var c = _clouds[i];
                var on = i < Visible;
                if (c.T.gameObject.activeSelf != on) c.T.gameObject.SetActive(on);
                if (!on) continue;
                var rel = new Vector2(Wrap(c.Home.x + _travel.x - centre.x, Extent), Wrap(c.Home.y + _travel.y - centre.y, Extent));
                c.T.position = new Vector3(centre.x + rel.x, c.Height, centre.y + rel.y);
            }
            if (look != null)
            {
                var tint = look.CloudColour;
                if (tint != _tint) { _tint = tint; _material.SetColor(IdBaseColor, tint); }
                var shade = Mathf.Lerp(0.42f, 0.18f, Mathf.Clamp01(look.Clouds));     // overcast skies are flatter
                if (shade != _shade) { _shade = shade; _material.SetFloat(IdShade, shade); }
            }
        }
    }
}
