using System.Collections.Generic;
using System.IO;
using TerribleTransit.Contracts;
using UnityEditor;
using UnityEngine;

namespace TerribleTransit.Routes.Editor
{
    /// <summary>K01 authoring tool. Headless: Unity -batchmode -executeMethod TerribleTransit.Routes.Editor.RouteTool.BakeSamples</summary>
    public static class RouteTool
    {
        const string Samples = "Assets/Routes/Samples", Baked = "Assets/Routes/Samples/baked";

        [MenuItem("Terrible Transit/Routes/Bake sample chunks")]
        public static void BakeSamples()
        {
            var issues = new List<string>();
            var res = RouteBaker.BakeDirectory(Samples, Baked, issues);
            foreach (var i in issues) Debug.LogError("RouteTool: " + i);
            if (!res.IsOk) { Debug.LogError("RouteTool: bake failed: " + res); if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            AssetDatabase.Refresh();
            Debug.Log("RouteTool: baked and validated sample chunks into " + Baked);
        }

        [MenuItem("Terrible Transit/Routes/Bake Stage 1 routes")]
        public static void BakeStage1()
        {
            bool ok = true;
            foreach (var name in new[] { "RouteA_DowntownLoop", "RouteB_HillRoad" })
            {
                var issues = new List<string>(); var res = RouteBaker.BakeDirectory("Assets/Routes/Stage1/" + name, "Assets/Routes/Stage1/" + name + "/baked", issues);
                foreach (var i in issues) Debug.LogError("RouteTool: " + name + ": " + i);
                if (!res.IsOk) { ok = false; Debug.LogError("RouteTool: " + name + " failed: " + res); }
            }
            AssetDatabase.Refresh();
            if (!ok && Application.isBatchMode) EditorApplication.Exit(1);
            if (ok) Debug.Log("RouteTool: baked and validated both Stage 1 routes");
        }

        /// <summary>Greybox: one stretched cube per centerline segment (road) under a root object.</summary>
        public static GameObject BuildGreybox(ChunkData chunk)
        {
            var root = new GameObject("Greybox_" + chunk.Id);
            for (int i = 0; i + 1 < chunk.Points.Length; i++)
            {
                var a = new Vector3(chunk.Points[i].X, chunk.Points[i].Y, chunk.Points[i].Z); var b = new Vector3(chunk.Points[i + 1].X, chunk.Points[i + 1].Y, chunk.Points[i + 1].Z);
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube); seg.name = "Road" + i; seg.transform.SetParent(root.transform, false);
                seg.transform.position = (a + b) * 0.5f - new Vector3(0, 0.1f, 0); seg.transform.rotation = Quaternion.LookRotation(b - a);
                seg.transform.localScale = new Vector3(8f, 0.2f, (b - a).magnitude * 1.02f);
            }
            return root;
        }
    }
}