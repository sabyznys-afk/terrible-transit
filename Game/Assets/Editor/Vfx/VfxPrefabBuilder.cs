using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.EditorTools
{
    /// <summary>One particle layer of an effect, as stored in Documentation/VFX_CATALOGUE.json. Field names are the JSON keys.</summary>
    [Serializable]
    public sealed class VfxLayerData
    {
        public string name, shape, blend, sizeCurve, emitter;
        public float[] colourStart, colourEnd, ink;
        public float inkWidth, softness, points, inner, thin;
        public float sizeMin, sizeMax, lifeMin, lifeMax, rate, speedMin, speedMax, gravity;
        public float emitterRadius, emitterAngle, spin, noise, startDelay;
        public int burst, maxParticles;
        public bool stretch, localSpace;
    }

    [Serializable]
    public sealed class VfxEffectData
    {
        public string id, category, anchor, wordKey, prefab;
        public bool loop;
        public float duration;
        public VfxLayerData[] layers;
    }

    [Serializable]
    public sealed class VfxCatalogueData
    {
        public int schema;
        public string status, shaderName;
        public VfxEffectData[] effects;
    }

    /// <summary>
    /// G08: builds one prefab per catalogue effect from code, with Unity's ParticleSystem and the TerribleTransit/ComicFx shader. No external art.
    /// CANDIDATES awaiting owner approval: nobody has seen the result. Menu: Terrible Transit/Art/Build VFX prefabs (candidates).
    /// Batch: Tools/Build/build_vfx.ps1, or Unity -batchmode -executeMethod TerribleTransit.EditorTools.VfxPrefabBuilder.BuildAllBatch.
    /// Idempotent: prefabs and materials it made are rewritten in place. Each prefab root is an empty-looking object whose first layer is the root
    /// ParticleSystem and whose other layers are children, so ParticleSystem.Play(true) on the root plays the whole effect. Anchors (where the
    /// effect is placed) are in the catalogue; spawning is the game's job.
    /// </summary>
    public static class VfxPrefabBuilder
    {
        const string CatalogueRel = "../Documentation/VFX_CATALOGUE.json"; // relative to the Game folder (the Unity project root)
        const string PrefabDir = "Assets/Art/Vfx/Prefabs";
        const string MaterialDir = "Assets/Art/Vfx/Materials";
        static readonly string[] ShapeNames = { "disc", "spiked", "ring", "streak", "square", "exclaim", "drop", "heart", "bolt", "note" };
        static readonly HashSet<string> Upright = new HashSet<string> { "exclaim", "drop", "heart", "bolt", "note" };

        [MenuItem("Terrible Transit/Art/Build VFX prefabs (candidates)")]
        public static void BuildAllMenu() { int failed = BuildAll(); if (failed > 0) Debug.LogError("VfxPrefabBuilder: " + failed + " effect(s) failed"); }

        public static void BuildAllBatch() { EditorApplication.Exit(BuildAll() == 0 ? 0 : 1); }

        public static string CataloguePath() { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", CatalogueRel)); }

        /// <summary>Returns the number of effects that failed (0 = all built).</summary>
        public static int BuildAll()
        {
            string path = CataloguePath();
            if (!File.Exists(path)) { Debug.LogError("VfxPrefabBuilder: catalogue not found: " + path); return 1; }
            var cat = JsonUtility.FromJson<VfxCatalogueData>(File.ReadAllText(path, Encoding.UTF8));
            if (cat == null || cat.effects == null || cat.effects.Length == 0) { Debug.LogError("VfxPrefabBuilder: catalogue is empty or unreadable"); return 1; }
            Shader shader = Shader.Find(cat.shaderName);
            if (shader == null) { Debug.LogError("VfxPrefabBuilder: shader not found (not compiled yet?): " + cat.shaderName); return cat.effects.Length; }
            EnsureFolder("Assets/Art/Vfx"); EnsureFolder(PrefabDir); EnsureFolder(MaterialDir);

            int failed = 0, built = 0;
            var materials = new Dictionary<string, Material>();
            // A07: no StartAssetEditing batch. The prefabs point at materials created in this same run, and a deferred import can save a prefab with a missing material.
            foreach (var e in cat.effects)
            {
                try { BuildEffect(e, shader, materials); built++; }
                catch (Exception ex) { failed++; Debug.LogError("VfxPrefabBuilder: " + e.id + ": " + ex.Message); }
            }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("VfxPrefabBuilder: " + built + " prefabs built, " + failed + " failed, " + materials.Count + " materials. CANDIDATES awaiting owner approval.");
            return failed;
        }

        static void BuildEffect(VfxEffectData e, Shader shader, Dictionary<string, Material> materials)
        {
            if (e.layers == null || e.layers.Length == 0) throw new InvalidOperationException("no layers");
            string fileName = e.id.Replace('.', '_');
            var root = new GameObject(fileName);
            try
            {
                for (int i = 0; i < e.layers.Length; i++)
                {
                    var l = e.layers[i];
                    GameObject host = root;
                    if (i > 0) { host = new GameObject(string.IsNullOrEmpty(l.name) ? "layer" + i : l.name + i); host.transform.SetParent(root.transform, false); }
                    var ps = host.AddComponent<ParticleSystem>();
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    // a ParticleSystem emits along +Z: face up for most layers, back along the bus for streaks (stretched lines)
                    host.transform.localRotation = l.stretch ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.Euler(-90f, 0f, 0f);
                    Configure(ps, e, l, i, GetMaterial(shader, l, materials));
                }
                // the anchor travels with the prefab: the game reads the child name "anchor.<name>" to place the effect on the bus
                var tag = new GameObject("anchor." + (string.IsNullOrEmpty(e.anchor) ? "bus_front" : e.anchor)); tag.transform.SetParent(root.transform, false);
                if (PrefabUtility.SaveAsPrefabAsset(root, e.prefab) == null) throw new InvalidOperationException("could not save " + e.prefab);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static void Configure(ParticleSystem ps, VfxEffectData e, VfxLayerData l, int index, Material mat)
        {
            var main = ps.main;
            main.duration = Mathf.Max(0.5f, e.duration);
            main.loop = e.loop;
            main.playOnAwake = true;
            main.startDelay = l.startDelay;
            main.startLifetime = new ParticleSystem.MinMaxCurve(l.lifeMin, l.lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(l.speedMin, l.speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(l.sizeMin, l.sizeMax);
            main.startColor = Color.white; // the colour comes from the lifetime gradient
            bool upright = Upright.Contains(l.shape);
            main.startRotation = upright ? new ParticleSystem.MinMaxCurve(-0.15f, 0.15f) : new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = l.gravity;
            main.simulationSpace = l.localSpace ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(1, l.maxParticles);
            main.stopAction = ParticleSystemStopAction.None;
            ps.useAutoRandomSeed = false;
            ps.randomSeed = StableSeed(e.id, index);

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = l.rate;
            if (l.burst > 0) em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(l.burst, 1, 1000)) });

            var sh = ps.shape;
            sh.enabled = true;
            switch (l.emitter)
            {
                case "cone": sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = l.emitterAngle; sh.radius = Mathf.Max(0.01f, l.emitterRadius); break;
                case "sphere": sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = Mathf.Max(0.01f, l.emitterRadius); break;
                case "circle": sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = Mathf.Max(0.01f, l.emitterRadius); sh.arc = 360f; break;
                case "box": sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(l.emitterRadius, l.emitterRadius * 0.5f, 0.2f); break;
                default: sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.01f; break; // "point"
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Color c0 = ToColor(l.colourStart), c1 = ToColor(l.colourEnd);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(c0.r, c0.g, c0.b), 0f), new GradientColorKey(new Color(c1.r, c1.g, c1.b), 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(c0.a, 0.08f),
                    new GradientAlphaKey(Mathf.Lerp(c0.a, c1.a, 0.85f), 0.85f), new GradientAlphaKey(c1.a, 0.97f), new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, SizeCurve(l.sizeCurve));

            var rot = ps.rotationOverLifetime;
            rot.enabled = Mathf.Abs(l.spin) > 0.01f;
            if (rot.enabled) rot.z = new ParticleSystem.MinMaxCurve(-l.spin * Mathf.Deg2Rad, l.spin * Mathf.Deg2Rad);

            var noise = ps.noise;
            noise.enabled = l.noise > 0.001f;
            if (noise.enabled) { noise.strength = l.noise; noise.frequency = 0.6f; noise.quality = ParticleSystemNoiseQuality.Low; }

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = l.stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (l.stretch) { r.velocityScale = 0.12f; r.lengthScale = 2f; }
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            r.sortingFudge = -index; // later layers draw on top
        }

        static AnimationCurve SizeCurve(string kind)
        {
            switch (kind)
            {
                case "grow": return new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f));
                case "shrink": return new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f));
                case "pop": return new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.12f, 1.25f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.9f));
                default: return AnimationCurve.Linear(0f, 1f, 1f, 1f);
            }
        }

        static Material GetMaterial(Shader shader, VfxLayerData l, Dictionary<string, Material> cache)
        {
            float inkA = l.ink != null && l.ink.Length == 4 ? l.ink[3] : 0f;
            float inkWidth = inkA > 0f ? l.inkWidth : 0f;
            string key = string.Join("|", l.shape, l.blend, inkWidth.ToString("F3"), l.softness.ToString("F3"), l.points.ToString("F1"), l.inner.ToString("F3"), l.thin.ToString("F3"), l.stretch);
            Material m;
            if (cache.TryGetValue(key, out m)) return m;
            string path = MaterialDir + "/mat_ttfx_" + l.shape + "_" + l.blend + "_" + Hash8(key) + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetFloat("_Shape", Mathf.Max(0, Array.IndexOf(ShapeNames, l.shape)));
            m.SetColor("_Color", Color.white);
            Color ink = ToColor(l.ink);
            m.SetColor("_InkColor", new Color(ink.r, ink.g, ink.b, 1f));
            m.SetFloat("_InkWidth", inkWidth);
            m.SetFloat("_Softness", Mathf.Max(0.002f, l.softness));
            m.SetFloat("_Points", l.points);
            m.SetFloat("_Inner", l.inner);
            m.SetFloat("_Thin", l.thin);
            m.SetFloat("_StreakAlongY", l.stretch ? 1f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(l.blend == "add" ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            cache[key] = m;
            return m;
        }

        static Color ToColor(float[] c)
        {
            return c != null && c.Length == 4 ? new Color(c[0], c[1], c[2], c[3]) : new Color(0f, 0f, 0f, 0f);
        }

        static string Hash8(string s)
        {
            using (var md5 = MD5.Create())
            {
                var h = md5.ComputeHash(Encoding.UTF8.GetBytes(s));
                var sb = new StringBuilder();
                for (int i = 0; i < 4; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        static uint StableSeed(string id, int index)
        {
            using (var md5 = MD5.Create())
            {
                var h = md5.ComputeHash(Encoding.UTF8.GetBytes(id + "#" + index));
                return BitConverter.ToUInt32(h, 0);
            }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
