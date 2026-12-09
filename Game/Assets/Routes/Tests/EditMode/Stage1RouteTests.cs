using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes.Tests
{
    public class Stage1RouteTests
    {
        static readonly string[] Routes = { "Stage1/RouteA_DowntownLoop", "Stage1/RouteB_HillRoad", "Stage2/RouteC_Harbour", "Stage2/RouteD_Ridge" };

        static RouteSource Load(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "Routes", name));
            var files = Directory.GetFiles(dir, "*.yaml"); Array.Sort(files, StringComparer.Ordinal);
            var texts = new List<string>(); foreach (var f in files) texts.Add(File.ReadAllText(f));
            var baked = RouteBaker.BakeSpecs(texts); Assert.IsTrue(baked.IsOk, baked.Detail); return new RouteSource(name, baked.Value);
        }

        [TestCaseSource(nameof(Routes))] public void Route_Has_12_Chunks_Valid_And_Every_Chunk_Has_A_Stop(string name)
        {
            var r = Load(name); Assert.AreEqual(12, r.ChunkCount); Assert.AreEqual(1800f, r.TotalLengthMeters, 12f);
            var issues = new List<string>(); Assert.IsTrue(r.Validate(issues).IsOk, string.Join("; ", issues));
            for (int i = 0; i < 12; i++) Assert.GreaterOrEqual(r.StopPositions(i).Count, 1, "chunk " + i + " needs a stop");
            Assert.AreEqual(r.GetChunk(0).Value.Stage, r.GetChunk(11).Value.Stage); Assert.That(r.GetChunk(0).Value.Stage, Is.EqualTo(name.StartsWith("Stage1") ? 1 : 2));
        }

        [Test] public void Two_Routes_Differ_And_Chunk_Ids_Are_Unique_Across_Routes()
        {
            var a = Load(Routes[0]); var b = Load(Routes[2]); var ids = new HashSet<string>();
            for (int i = 0; i < 12; i++) { Assert.IsTrue(ids.Add(a.GetChunk(i).Value.Id)); Assert.IsTrue(ids.Add(b.GetChunk(i).Value.Id)); }
            Assert.AreNotEqual(a.GetChunk(5).Value.ContentHash, b.GetChunk(5).Value.ContentHash);
        }
    }
}