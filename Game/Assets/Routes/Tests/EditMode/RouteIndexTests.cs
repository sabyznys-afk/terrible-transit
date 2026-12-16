using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace TerribleTransit.Routes.Tests
{
    /// <summary>K01/K02/K03: route index loads every indexed folder into a RouteSource; dressing hooks parse and validate.</summary>
    public class RouteIndexTests
    {
        static string Root => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "Routes"));
        static IEnumerable<string> AllFolders => RouteIndex.All.Select(e => e.Folder);
        static IEnumerable<string> Stage2Folders => RouteIndex.ForStage(2).Select(e => e.Folder);
        static IEnumerable<string> Stage1Folders => RouteIndex.ForStage(1).Select(e => e.Folder);

        [Test] public void Index_Lists_Every_Route_Folder_On_Disk_And_Nothing_Else()
        {
            var onDisk = new List<string>();
            foreach (var stageDir in Directory.GetDirectories(Root, "Stage*"))
                foreach (var d in Directory.GetDirectories(stageDir))
                    if (Directory.GetFiles(d, "*.yaml").Length > 0) onDisk.Add(Path.GetFileName(stageDir) + "/" + Path.GetFileName(d));
            onDisk.Sort(StringComparer.Ordinal);
            var indexed = AllFolders.ToList(); indexed.Sort(StringComparer.Ordinal);
            CollectionAssert.AreEqual(onDisk, indexed);
            foreach (var e in RouteIndex.All) Assert.IsTrue(e.Folder.StartsWith("Stage" + e.Stage + "/"), e.Folder + " stage mismatch");
            Assert.AreEqual(2, RouteIndex.ForStage(1).Count()); Assert.AreEqual(2, RouteIndex.ForStage(2).Count());
        }

        [TestCaseSource(nameof(AllFolders))] public void Indexed_Route_Loads_Into_RouteSource_And_Validates(string folder)
        {
            var r = RouteIndex.Load(Root, folder); Assert.IsTrue(r.IsOk, r.Detail);
            var issues = new List<string>(); Assert.IsTrue(r.Value.Validate(issues).IsOk, string.Join("; ", issues));
            Assert.AreEqual(12, r.Value.ChunkCount);
        }

        [TestCaseSource(nameof(Stage2Folders))] public void Stage2_Route_Is_Stage2_And_Spawn_Tables_Validate(string folder)
        {
            var r = RouteIndex.Load(Root, folder); Assert.IsTrue(r.IsOk, r.Detail);
            for (int i = 0; i < r.Value.ChunkCount; i++) Assert.AreEqual(2, r.Value.GetChunk(i).Value.Stage);
            var tables = SpawnTableLoader.LoadDirectory(Path.Combine(Root, folder)); Assert.IsTrue(tables.IsOk, tables.Detail);
            var issues = new List<SpawnIssue>();
            Assert.IsTrue(SpawnValidator.Validate(r.Value, tables.Value, SpawnAssetRegistry.Placeholder(), issues).IsOk, string.Join("; ", issues));
        }

        [Test] public void Missing_Folder_Is_NotFound_Not_A_Throw()
        {
            Assert.IsFalse(RouteIndex.Load(Root, "Stage9/Nope").IsOk);
            Assert.IsFalse(RouteIndex.Load(null, "x").IsOk);
        }

        // ---- K02 dressing hooks ----

        [TestCaseSource(nameof(Stage1Folders))] public void Stage1_Every_Chunk_Has_Valid_Dressing_Hooks(string folder)
        {
            var r = RouteIndex.Load(Root, folder); Assert.IsTrue(r.IsOk, r.Detail);
            var tables = SpawnTableLoader.LoadDirectory(Path.Combine(Root, folder)); Assert.IsTrue(tables.IsOk, tables.Detail);
            Assert.AreEqual(r.Value.ChunkCount, tables.Value.Count);
            foreach (var t in tables.Value) Assert.GreaterOrEqual(t.Dressing.Count, 1, t.ChunkId + " has no dressing hook");
            var issues = new List<SpawnIssue>();
            Assert.IsTrue(SpawnValidator.Validate(r.Value, tables.Value, SpawnAssetRegistry.Placeholder(), issues).IsOk, string.Join("; ", issues));
        }

        const string Table = "chunk: s1a_c00\nhalf_width: 8\nroad_half_width: 4\ncollision: [0, 150]\n";

        [Test] public void Dressing_Parses_And_Round_Trips()
        {
            var p = SpawnYaml.Parse(Table + "dressing: [0.25, -7.5, shopfront]\nspawns:\n  - {kind: pedestrian, t: 0.5, lateral: 6}\n");
            Assert.IsTrue(p.IsOk, p.Detail); Assert.AreEqual(1, p.Value.Dressing.Count);
            Assert.AreEqual("shopfront", p.Value.Dressing[0].Hook); Assert.AreEqual(0.25f, p.Value.Dressing[0].T, 1e-6f); Assert.AreEqual(-7.5f, p.Value.Dressing[0].Lateral, 1e-6f);
            var text = SpawnYaml.Write(p.Value); var back = SpawnYaml.Parse(text); Assert.IsTrue(back.IsOk, back.Detail); Assert.AreEqual(text, SpawnYaml.Write(back.Value));
            Assert.IsFalse(SpawnYaml.Parse(Table + "dressing: [0.25, -7.5]\n").IsOk, "missing hook id");
            Assert.IsFalse(SpawnYaml.Parse(Table + "dressing: [x, -7.5, shopfront]\n").IsOk, "bad number");
        }

        [TestCase("dressing: [0.5, -7.5, spaceship]")]   // unknown hook
        [TestCase("dressing: [1.5, -7.5, shopfront]")]   // t out of range
        [TestCase("dressing: [0.5, -9.5, shopfront]")]   // beyond half_width
        [TestCase("dressing: [0.5, 1.0, shopfront]")]    // on the road
        public void Bad_Dressing_Hook_Is_Reported(string line)
        {
            var r = RouteIndex.Load(Root, "Stage1/RouteA_DowntownLoop"); Assert.IsTrue(r.IsOk, r.Detail);
            var tables = SpawnTableLoader.LoadDirectory(Path.Combine(Root, "Stage1/RouteA_DowntownLoop")).Value;
            var bad = SpawnYaml.Parse(SpawnYaml.Write(tables[0]).Replace("spawns:\n", line + "\nspawns:\n")); Assert.IsTrue(bad.IsOk, bad.Detail);
            tables[0] = bad.Value;
            var issues = new List<SpawnIssue>();
            Assert.IsFalse(SpawnValidator.Validate(r.Value, tables, SpawnAssetRegistry.Placeholder(), issues).IsOk);
            Assert.IsTrue(issues.Any(i => i.Rule == SpawnRule.BadDressingHook && i.ChunkId == tables[0].ChunkId), string.Join("; ", issues));
        }
    }
}
