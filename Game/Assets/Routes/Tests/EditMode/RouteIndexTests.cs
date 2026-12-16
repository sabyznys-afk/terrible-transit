using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes.Tests
{
    /// <summary>K01/K02/K03: route index loads every indexed folder into a RouteSource; dressing hooks parse and validate.</summary>
    public class RouteIndexTests
    {
        static string Root => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "Routes"));
        static IEnumerable<string> AllFolders => RouteIndex.All.Select(e => e.Folder);
        static IEnumerable<string> Stage2Folders => RouteIndex.ForStage(2).Select(e => e.Folder);
        static IEnumerable<string> Stage1Folders => RouteIndex.ForStage(1).Select(e => e.Folder);
        static IEnumerable<string> Stage3Folders => RouteIndex.ForStage(3).Select(e => e.Folder);
        static IEnumerable<string> Stage4Folders => RouteIndex.ForStage(4).Select(e => e.Folder);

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
            Assert.AreEqual(folder.StartsWith("Stage4/") ? 20 : 12, r.Value.ChunkCount);
        }

        [TestCaseSource(nameof(Stage2Folders))] public void Stage2_Route_Is_Stage2_And_Spawn_Tables_Validate(string folder)
        {
            var r = RouteIndex.Load(Root, folder); Assert.IsTrue(r.IsOk, r.Detail);
            for (int i = 0; i < r.Value.ChunkCount; i++) Assert.AreEqual(2, r.Value.GetChunk(i).Value.Stage);
            var tables = SpawnTableLoader.LoadDirectory(Path.Combine(Root, folder)); Assert.IsTrue(tables.IsOk, tables.Detail);
            var issues = new List<SpawnIssue>();
            Assert.IsTrue(SpawnValidator.Validate(r.Value, tables.Value, SpawnAssetRegistry.Placeholder(), issues).IsOk, string.Join("; ", issues));
        }

        // ---- K04 Stage 3 ----

        [Test] public void Stage3_Has_At_Least_One_Indexed_Route() => Assert.GreaterOrEqual(RouteIndex.ForStage(3).Count(), 1);

        [TestCaseSource(nameof(Stage3Folders))] public void Stage3_Route_Is_Stage3_With_Hooks_And_Spawn_Tables_Validate(string folder)
        {
            var r = RouteIndex.Load(Root, folder); Assert.IsTrue(r.IsOk, r.Detail);
            Assert.AreEqual(12, r.Value.ChunkCount);
            for (int i = 0; i < r.Value.ChunkCount; i++) Assert.AreEqual(3, r.Value.GetChunk(i).Value.Stage);
            var tables = SpawnTableLoader.LoadDirectory(Path.Combine(Root, folder)); Assert.IsTrue(tables.IsOk, tables.Detail);
            Assert.AreEqual(r.Value.ChunkCount, tables.Value.Count);
            foreach (var t in tables.Value) Assert.GreaterOrEqual(t.Dressing.Count, 1, t.ChunkId + " has no dressing hook");
            var issues = new List<SpawnIssue>();
            Assert.IsTrue(SpawnValidator.Validate(r.Value, tables.Value, SpawnAssetRegistry.Placeholder(), issues).IsOk, string.Join("; ", issues));
        }

        static int Danger(SpawnTable t) => t.Spawns.Count(s => s.Kind == SpawnKinds.Obstacle || s.Kind == SpawnKinds.Hazard);

        /// <summary>Stage 3 is harder than every Stage 2 route (more obstacles+hazards in total and in the busiest chunk) and ramps up: no chunk is easier than the one before.</summary>
        [TestCaseSource(nameof(Stage3Folders))] public void Stage3_Route_Is_Harder_Than_Stage2_And_Ramps_Up(string folder)
        {
            var s3 = SpawnTableLoader.LoadDirectory(Path.Combine(Root, folder)).Value.OrderBy(t => t.ChunkId, StringComparer.Ordinal).ToList();
            for (int i = 1; i < s3.Count; i++) Assert.GreaterOrEqual(Danger(s3[i]), Danger(s3[i - 1]), s3[i].ChunkId + " is easier than " + s3[i - 1].ChunkId);
            foreach (var f2 in Stage2Folders)
            {
                var s2 = SpawnTableLoader.LoadDirectory(Path.Combine(Root, f2)).Value;
                Assert.Greater(s3.Sum(Danger), s2.Sum(Danger), folder + " not harder in total than " + f2);
                Assert.Greater(s3.Max(Danger), s2.Max(Danger), folder + " busiest chunk not harder than " + f2);
            }
        }

        // ---- K05 Stage 4 ----

        [Test] public void Stage4_Has_Twenty_Chunks_In_The_Index()
        {
            Assert.AreEqual(20, Stage4Folders.Sum(f => RouteIndex.Load(Root, f).Value.ChunkCount));
        }

        [TestCaseSource(nameof(Stage4Folders))] public void Stage4_Route_Is_Stage4_With_Spawn_Tables_Hooks_And_Bounded_Turns(string folder)
        {
            var r = RouteIndex.Load(Root, folder); Assert.IsTrue(r.IsOk, r.Detail);
            var tables = SpawnTableLoader.LoadDirectory(Path.Combine(Root, folder)); Assert.IsTrue(tables.IsOk, tables.Detail);
            Assert.AreEqual(r.Value.ChunkCount, tables.Value.Count);
            foreach (var t in tables.Value) Assert.GreaterOrEqual(t.Dressing.Count, 1, t.ChunkId + " has no dressing hook");
            var issues = new List<SpawnIssue>();
            Assert.IsTrue(SpawnValidator.Validate(r.Value, tables.Value, SpawnAssetRegistry.Placeholder(), issues).IsOk, string.Join("; ", issues));
            for (int i = 0; i < r.Value.ChunkCount; i++)
            {
                Assert.AreEqual(4, r.Value.GetChunk(i).Value.Stage);
                var a = r.Value.Sample(i, 0f).Tangent; var b = r.Value.Sample(i, 1f).Tangent;
                double turn = Math.Acos(Math.Min(1.0, Math.Max(-1.0, a.X * b.X + a.Z * b.Z))) * 180.0 / Math.PI;
                Assert.LessOrEqual(turn, 51.0, "chunk " + i + " turns more than 50 degrees (ChaosMonkey jump limit)");
            }
        }

        /// <summary>A journey out of town must not cross or run into itself: points of chunks that are not neighbours stay apart.</summary>
        [TestCaseSource(nameof(Stage4Folders))] public void Stage4_Route_Does_Not_Cross_Itself(string folder)
        {
            var r = RouteIndex.Load(Root, folder).Value;
            for (int i = 0; i < r.ChunkCount; i++)
                for (int j = i + 2; j < r.ChunkCount; j++)
                    for (int a = 0; a <= 20; a++)
                        for (int b = 0; b <= 20; b++)
                            if (!(j == i + 2 && a == 20 && b == 0))
                                Assert.Greater((r.Sample(i, a / 20f).Position - r.Sample(j, b / 20f).Position).SqrMagnitude, 20f * 20f, "chunks " + i + " and " + j + " come within 20 m");
        }

        [TestCaseSource(nameof(Stage4Folders))] public void Stage4_Route_Ramps_Up_And_Is_Longer_Than_Stage3(string folder)
        {
            var s4 = SpawnTableLoader.LoadDirectory(Path.Combine(Root, folder)).Value.OrderBy(t => t.ChunkId, StringComparer.Ordinal).ToList();
            for (int i = 1; i < s4.Count; i++) Assert.GreaterOrEqual(Danger(s4[i]), Danger(s4[i - 1]), s4[i].ChunkId + " is easier than " + s4[i - 1].ChunkId);
            foreach (var f3 in Stage3Folders) Assert.Greater(s4.Sum(Danger), SpawnTableLoader.LoadDirectory(Path.Combine(Root, f3)).Value.Sum(Danger), folder + " not harder in total than " + f3);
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
