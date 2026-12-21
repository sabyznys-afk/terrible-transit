using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TerribleTransit.WN.Editor
{
    /// <summary>Imports the buses (the 14.5 m city bus and every bus with its own body) and writes their prefabs: three materials, convex colliders, LODs and gameplay anchors.</summary>
    public static class CityBus14Builder
    {
        public const string Folder = "Assets/Art/WN/CityBus14";
        public const string Fbx = Folder + "/TT_CityBus14.fbx";
        public const string Prefab = "Assets/Art/WN/Prefabs/TT_CityBus14.prefab";

        /// <summary>The buses with their own body: their BusType's name, their recipe's asset name and folder, and their layout file.</summary>
        public static readonly (string type, string name, string layout)[] Bodies =
        {
            ("Minibus", "Minibus", "minibus_layout"),
            ("RegionalCoach", "RegionalCoach", "regional_coach_layout"),
            ("HighwayCoach", "HighwayCoach", "highway_coach_layout"),
            ("PartyBus", "PartyBus", "party_bus_layout"),
        };
        public static string PrefabOf(string name) => "Assets/Art/WN/Prefabs/TT_" + name + ".prefab";
        public static string LayoutPath(string layout) => "Assets/Layout/" + layout + ".json";

        // dropped entirely at the farthest level: nobody can see inside from there
        static readonly string[] Interior = { "seat_", "grab_", "control_", "station_plate_", "interior_lining", "dashboard", "driver_", "steering_column",
            "navigator_desk", "fare_box", "entertainer_", "door_pedestal", "door_sill_marks", "roof_access_ladder", "supervisor_desk", "mechanic_panel", "ceiling_lights", "floor", "wheel_housings" };

        // what goes away when a view hides the roof: everything that sits on or hangs from the upper body
        static readonly string[] OnTheRoof = { "body_upper", "body_window_band", "interior_lining", "roof_", "ceiling_", "glass_",
            "destination_sign_front", "route_number_rear", "mirror_" };

        /// <summary>True for parts hidden in roof-off views.  The ladder is inside the cabin and stays, despite its "roof_" prefix.</summary>
        public static bool HiddenWithRoof(string name) => !name.StartsWith("roof_access_ladder") && OnTheRoof.Any(name.StartsWith);

        [MenuItem("Terrible Transit/Build the bus prefabs")]
        public static void Build()
        {
            Build(Folder, "TT_CityBus14", Prefab, "Assets/Layout/city_bus_layout.json");
            foreach (var bus in Bodies) Build("Assets/Art/WN/" + bus.name, "TT_" + bus.name, PrefabOf(bus.name), LayoutPath(bus.layout));
        }

        static void Build(string folder, string asset, string prefab, string layout)
        {
            string fbx = folder + "/" + asset + ".fbx", palette = folder + "/" + asset + "_textures/" + asset + "_tt_palette.png";
            var texture = (TextureImporter)AssetImporter.GetAtPath(palette);
            if (texture == null) throw new InvalidOperationException("palette texture missing: " + palette);
            texture.mipmapEnabled = false; texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Clamp;
            texture.textureCompression = TextureImporterCompression.Uncompressed; texture.sRGBTexture = true; texture.maxTextureSize = 512;
            texture.SaveAndReimport();
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(palette);

            WNProofBuilder.ConfigureModel(fbx);
            WNProofBuilder.RemapMaterials(fbx, folder + "/Materials", m =>
            {
                if (m.name.StartsWith("tt_glass")) return new WNProofBuilder.MatSpec { Toybox = true, Srgb = new Color(0.55f, 0.72f, 0.80f, 0.22f), Transparent = true };
                bool glow = m.name.Contains("glow");
                return new WNProofBuilder.MatSpec { Toybox = true, Srgb = Color.white, BaseMap = map, Emission = glow ? Color.white * 0.6f : Color.black };
            });
            var glowing = AssetDatabase.LoadAssetAtPath<Material>(folder + "/Materials/tt_palette_glow.mat");
            if (glowing != null)
            {
                // without the keyword the emission colour and map are ignored: lamps, signs and screens stay unlit
                glowing.EnableKeyword("_EMISSION");
                glowing.SetColor("_EmissionColor", new Color(0.6f, 0.6f, 0.6f));
                glowing.SetTexture("_EmissionMap", map);
                glowing.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                EditorUtility.SetDirty(glowing);
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            int colliders = WNProofBuilder.AddUcxColliders(instance);
            var counts = AddLods(instance);
            foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("damage_")) t.gameObject.SetActive(false);       // the damage models wait until BusDamageView shows them
            AddAnchors(instance, JObject.Parse(File.ReadAllText(layout)));
            PrefabUtility.SaveAsPrefabAsset(instance, prefab);
            Object.DestroyImmediate(instance);
            AssetDatabase.SaveAssets();
            Debug.Log($"{asset} prefab: {colliders} colliders, triangles LOD0 {counts[0]} LOD1 {counts[1]} LOD2 {counts[2]}");
        }

        static int[] AddLods(GameObject root)
        {
            var levels = new[] { new Dictionary<string, Renderer>(), new Dictionary<string, Renderer>(), new Dictionary<string, Renderer>() };
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var name = WNProofBuilder.LodBaseName(r.name, out var level);
                levels[level][name] = r;
            }
            foreach (var name in levels[0].Keys)
                for (int i = 1; i < 3; i++) if (!levels[i].ContainsKey(name)) levels[i][name] = levels[i - 1][name];
            var far = levels[2].Where(kv => !Interior.Any(p => kv.Key.StartsWith(p))).Select(kv => kv.Value).ToArray();
            var used = new[] { levels[0].Values.ToArray(), levels[1].Values.ToArray(), far };
            // interior parts that never appear far away still belong to the group, so they switch off with it
            var group = root.GetComponent<LODGroup>(); if (group == null) group = root.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.35f, used[0]), new LOD(0.12f, used[1]), new LOD(0.01f, used[2]) });
            group.RecalculateBounds();
            var all = used.SelectMany(u => u).Distinct();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (!all.Contains(r)) r.enabled = false;
            return used.Select(u => u.Sum(r => (int)(r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) > 0 ? Triangles(r) : 0))).ToArray();
        }

        static int Triangles(Renderer r)
        {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh; long indices = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) indices += mesh.GetIndexCount(i);
            return (int)(indices / 3);
        }

        /// <summary>Empties the game attaches things to, placed from the layout file (bus-local, y up, z forward).</summary>
        static void AddAnchors(GameObject root, JObject layout)
        {
            var anchors = new GameObject("Anchors").transform; anchors.SetParent(root.transform, false);
            void Add(string name, float x, float y, float z)
            {
                var t = new GameObject(name).transform; t.SetParent(anchors, false); t.position = new Vector3(x, y, z);
            }
            float floor = (float)layout["floorY"];
            int i = 0; foreach (var s in layout["seats"]) Add($"Seat_{i++:00}", (float)s["x"], floor, (float)s["z"]);
            i = 0; foreach (var s in layout["standing"]) Add($"Standing_{i++}", (float)s["x"], floor, (float)s["z"]);
            foreach (var s in layout["stations"])
            {
                Add("Station_" + (string)s["id"], (float)s["x"], (float)s["y"], (float)s["z"]);
                Add("Control_" + (string)s["id"], (float)s["cx"], (float)s["cy"], (float)s["cz"]);
            }
            foreach (var d in layout["doors"]) Add("Door_" + (string)d["id"], (float)layout["halfWidth"], floor, (float)d["z"]);
            Add("Hatch", (float)layout["hatch"]["x"], (float)layout["roofY"], (float)layout["hatch"]["z"]);
            Add("RoofWork", (float)layout["roofWork"]["x"], (float)layout["roofY"], (float)layout["roofWork"]["z"]);
        }
    }
}
