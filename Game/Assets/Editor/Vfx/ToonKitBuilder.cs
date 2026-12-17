using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TerribleTransit.EditorTools
{
    [Serializable]
    public sealed class LightingPresetData
    {
        public string id;
        public float[] sunEuler, sunColour, ambientSky, ambientEquator, ambientGround, fogColour;
        public float sunIntensity, shadowStrength, fogDensity;
    }

    [Serializable]
    public sealed class LightingPresetFile { public int schema; public string status; public LightingPresetData[] presets; }

    /// <summary>
    /// G02: builds the toon material set and applies lighting presets to the open scene. CANDIDATES awaiting owner approval, never seen in the game.
    /// Menu: Terrible Transit/Art/Build toon materials, and Terrible Transit/Art/Lighting/&lt;preset&gt;. Batch: BuildMaterialsBatch.
    /// The presets are plain data (Assets/Art/Toon/Lighting/LightingPresets.json); this class only copies them into RenderSettings and the sun.
    /// </summary>
    public static class ToonKitBuilder
    {
        const string MaterialDir = "Assets/Art/Toon/Materials";
        const string PresetPath = "Assets/Art/Toon/Lighting/LightingPresets.json";

        struct Look { public string name; public Color baseCol, shade, deep, rim; public float spec, rimAmount, outline, threshold, softness; }

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

        static Look[] Looks()
        {
            return new[]
            {
                new Look { name = "default",   baseCol = C(0.90f, 0.90f, 0.90f), shade = C(0.62f, 0.58f, 0.78f), deep = C(0.36f, 0.32f, 0.55f), rim = C(1f, 0.95f, 0.85f), spec = 0f,    rimAmount = 0.25f, outline = 0f,   threshold = 0.5f,  softness = 0.02f },
                new Look { name = "bus_red",   baseCol = C(0.82f, 0.16f, 0.14f), shade = C(0.60f, 0.40f, 0.62f), deep = C(0.34f, 0.18f, 0.40f), rim = C(1f, 0.85f, 0.75f), spec = 0.12f, rimAmount = 0.35f, outline = 1.2f, threshold = 0.5f,  softness = 0.015f },
                new Look { name = "bus_cream", baseCol = C(0.96f, 0.90f, 0.74f), shade = C(0.70f, 0.62f, 0.72f), deep = C(0.44f, 0.36f, 0.54f), rim = C(1f, 0.95f, 0.85f), spec = 0.05f, rimAmount = 0.25f, outline = 1.2f, threshold = 0.5f,  softness = 0.015f },
                new Look { name = "road_grey", baseCol = C(0.42f, 0.42f, 0.46f), shade = C(0.62f, 0.62f, 0.72f), deep = C(0.40f, 0.40f, 0.56f), rim = C(0f, 0f, 0f),       spec = 0f,    rimAmount = 0f,    outline = 0f,   threshold = 0.45f, softness = 0.05f },
                new Look { name = "character", baseCol = C(0.95f, 0.76f, 0.62f), shade = C(0.78f, 0.56f, 0.58f), deep = C(0.50f, 0.34f, 0.46f), rim = C(1f, 0.90f, 0.80f), spec = 0.04f, rimAmount = 0.30f, outline = 1.5f, threshold = 0.5f,  softness = 0.02f },
                new Look { name = "lamp_glow", baseCol = C(1.00f, 0.92f, 0.60f), shade = C(1.00f, 0.90f, 0.62f), deep = C(0.90f, 0.78f, 0.50f), rim = C(0f, 0f, 0f),       spec = 0f,    rimAmount = 0f,    outline = 0f,   threshold = 0.5f,  softness = 0.05f },
            };
        }

        [MenuItem("Terrible Transit/Art/Build toon materials (candidates)")]
        public static void BuildMaterialsMenu() { BuildMaterials(); }

        public static void BuildMaterialsBatch() { EditorApplication.Exit(BuildMaterials() > 0 ? 0 : 1); }

        /// <summary>Returns how many materials were written.</summary>
        public static int BuildMaterials()
        {
            Shader shader = Shader.Find("TerribleTransit/Toon");
            if (shader == null) { Debug.LogError("ToonKitBuilder: shader TerribleTransit/Toon not found (not compiled yet?)"); return 0; }
            EnsureFolder("Assets/Art/Toon/Materials");
            int n = 0;
            foreach (var look in Looks())
            {
                string path = MaterialDir + "/mat_tttoon_" + look.name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
                m.shader = shader;
                m.SetColor("_BaseColor", look.baseCol);
                m.SetColor("_ShadeColor", look.shade);
                m.SetColor("_DeepShadeColor", look.deep);
                m.SetColor("_RimColor", look.rim);
                m.SetFloat("_SpecSize", look.spec);
                m.SetFloat("_RimAmount", look.rimAmount);
                m.SetFloat("_OutlineWidth", look.outline);
                m.SetFloat("_Threshold", look.threshold);
                m.SetFloat("_Softness", look.softness);
                if (look.name == "lamp_glow") m.SetColor("_EmissionColor", new Color(1.6f, 1.3f, 0.7f, 1f));
                // the outline pass costs a second draw of the mesh: only materials that ask for one keep it
                m.SetShaderPassEnabled("SRPDefaultUnlit", look.outline > 0f);
                EditorUtility.SetDirty(m);
                n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("ToonKitBuilder: " + n + " toon materials written to " + MaterialDir + " (CANDIDATES awaiting owner approval)");
            return n;
        }

        [MenuItem("Terrible Transit/Art/Lighting/Day clear")] static void LDay() { ApplyPreset("day_clear"); }
        [MenuItem("Terrible Transit/Art/Lighting/Golden hour")] static void LGold() { ApplyPreset("golden_hour"); }
        [MenuItem("Terrible Transit/Art/Lighting/Overcast")] static void LOver() { ApplyPreset("overcast"); }
        [MenuItem("Terrible Transit/Art/Lighting/Night street")] static void LNight() { ApplyPreset("night_street"); }
        [MenuItem("Terrible Transit/Art/Lighting/Bus interior")] static void LBus() { ApplyPreset("bus_interior"); }

        /// <summary>Copies a preset into RenderSettings and the scene's sun (RenderSettings.sun, else the first directional light). Undoable.</summary>
        public static bool ApplyPreset(string id)
        {
            var file = JsonUtility.FromJson<LightingPresetFile>(File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", PresetPath))));
            if (file == null || file.presets == null) { Debug.LogError("ToonKitBuilder: cannot read " + PresetPath); return false; }
            LightingPresetData p = Array.Find(file.presets, x => x.id == id);
            if (p == null) { Debug.LogError("ToonKitBuilder: no lighting preset " + id); return false; }

            Light sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { sun = l; break; }
            if (sun != null)
            {
                Undo.RecordObject(sun, "Apply lighting preset " + id);
                Undo.RecordObject(sun.transform, "Apply lighting preset " + id);
                sun.transform.rotation = Quaternion.Euler(p.sunEuler[0], p.sunEuler[1], p.sunEuler[2]);
                sun.color = new Color(p.sunColour[0], p.sunColour[1], p.sunColour[2]);
                sun.intensity = p.sunIntensity;
                sun.shadowStrength = p.shadowStrength;
                RenderSettings.sun = sun;
            }
            else Debug.LogWarning("ToonKitBuilder: no directional light in the open scene; only ambient and fog were set");

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(p.ambientSky[0], p.ambientSky[1], p.ambientSky[2]);
            RenderSettings.ambientEquatorColor = new Color(p.ambientEquator[0], p.ambientEquator[1], p.ambientEquator[2]);
            RenderSettings.ambientGroundColor = new Color(p.ambientGround[0], p.ambientGround[1], p.ambientGround[2]);
            RenderSettings.fog = p.fogDensity > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(p.fogColour[0], p.fogColour[1], p.fogColour[2]);
            RenderSettings.fogDensity = p.fogDensity;
            Debug.Log("ToonKitBuilder: lighting preset " + id + " applied (CANDIDATE awaiting owner approval)");
            return true;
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
