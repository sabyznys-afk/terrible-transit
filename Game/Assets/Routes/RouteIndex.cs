using System;
using System.Collections.Generic;
using System.IO;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes
{
    /// <summary>K01/K03: the single list of route folders (relative to Assets/Routes) that the game loads into a RouteSource. No UnityEngine.</summary>
    public static class RouteIndex
    {
        public struct Entry { public string Folder; public int Stage; public Entry(string folder, int stage) { Folder = folder; Stage = stage; } }

        public static readonly Entry[] All =
        {
            new Entry("Stage1/RouteA_DowntownLoop", 1),
            new Entry("Stage1/RouteB_HillRoad", 1),
            new Entry("Stage2/RouteC_Harbour", 2),
            new Entry("Stage2/RouteD_Ridge", 2),
            new Entry("Stage3/RouteE_Quarry", 3),
            new Entry("Stage4/RouteF_Intercity", 4),
        };

        public static IEnumerable<Entry> ForStage(int stage) { foreach (var e in All) if (e.Stage == stage) yield return e; }

        /// <summary>Bakes the folder's chunk YAML files (file-name order) into a RouteSource. routesRoot = absolute path of Assets/Routes.</summary>
        public static Result<RouteSource> Load(string routesRoot, string folder)
        {
            if (string.IsNullOrEmpty(routesRoot) || string.IsNullOrEmpty(folder)) return Result<RouteSource>.Fail(ErrorCode.InvalidArgument, "routesRoot/folder");
            string dir = Path.Combine(routesRoot, folder);
            if (!Directory.Exists(dir)) return Result<RouteSource>.Fail(ErrorCode.NotFound, dir);
            var files = Directory.GetFiles(dir, "*.yaml"); Array.Sort(files, StringComparer.Ordinal);
            var texts = new List<string>(); foreach (var f in files) texts.Add(File.ReadAllText(f));
            var baked = RouteBaker.BakeSpecs(texts);
            if (!baked.IsOk) return Result<RouteSource>.Fail(baked.Code, folder + ": " + baked.Detail);
            return Result<RouteSource>.Ok(new RouteSource(folder, baked.Value));
        }
    }
}
