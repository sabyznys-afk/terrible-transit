using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes.Tests
{
    public class ChunkYamlTests
    {
        const string Straight = "id: a\nstage: 1\nstart: [0,0,0]\nheading_degrees: 0\ngenerate:\n  kind: straight\nstops: [0.5]\n";

        [Test] public void Parse_Generate_Straight_Is150m()
        {
            var r = ChunkYaml.Parse(Straight); Assert.IsTrue(r.IsOk, r.Detail);
            Assert.AreEqual(150f, r.Value.Length, 0.01f); Assert.AreEqual(61, r.Value.Points.Length);
        }

        [TestCase(45f)] [TestCase(-45f)] [TestCase(90f)] [TestCase(-90f)] [TestCase(180f)]
        public void Arc_LengthWithin1m_AndEndHeadingMatches(float turn)
        {
            var c = ChunkBuilder.Build("x", 1, Float3.Zero, 0, turn, null, out _, out float endHeading);
            Assert.AreEqual(150f, c.Length, 1.0f); Assert.AreEqual(turn, endHeading, 1e-3f);
        }

        [Test] public void Write_ThenParse_KeepsContentHash()
        {
            var a = ChunkYaml.Parse(Straight).Value; var b = ChunkYaml.Parse(ChunkYaml.Write(a));
            Assert.IsTrue(b.IsOk, b.Detail); Assert.AreEqual(a.ContentHash(), b.Value.ContentHash());
        }

        [Test] public void ContentHash_ChangesWhenGeometryChanges()
        {
            var a = ChunkYaml.Parse(Straight).Value; var b = ChunkYaml.Parse(Straight.Replace("[0.5]", "[0.6]")).Value;
            Assert.AreNotEqual(a.ContentHash(), b.ContentHash());
        }

        [TestCase(null, ErrorCode.InvalidArgument)]
        [TestCase("", ErrorCode.Malformed)]
        [TestCase("id: a\n", ErrorCode.Malformed)]
        [TestCase("id: a\ngenerate:\n  kind: spiral\n", ErrorCode.Malformed)]
        [TestCase("id: a\nbogus: 1\n", ErrorCode.Malformed)]
        [TestCase("id: a\nstops: [x]\ngenerate:\n  kind: straight\n", ErrorCode.Malformed)]
        [TestCase("id: a\npoints:\n  - [1,2]\n", ErrorCode.Malformed)]
        [TestCase("- [1,2,3]\n", ErrorCode.Malformed)]
        public void BadInput_ReturnsResult_NeverThrows(string text, ErrorCode expected)
        {
            var r = ChunkYaml.Parse(text); Assert.IsFalse(r.IsOk); Assert.AreEqual(expected, r.Code);
        }

        [Test] public void Oversize_IsRejected() => Assert.AreEqual(ErrorCode.Oversize, ChunkYaml.Parse(new string('#', 1_000_001)).Code);
    }

    public class RouteSourceTests
    {
        static RouteSource ThreeChunks()
        {
            var r = RouteBaker.BakeSpecs(new[]
            {
                "id: c0\nstart: [0,0,0]\nheading_degrees: 0\ngenerate:\n  kind: straight\nstops: [0.5]\n",
                "id: c1\ngenerate:\n  kind: arc\n  turn_degrees: -45\nstops: [0.3, 0.8]\n",
                "id: c2\ngenerate:\n  kind: arc\n  turn_degrees: 90\n",
            });
            Assert.IsTrue(r.IsOk, r.Detail); return new RouteSource("t", r.Value);
        }

        [Test] public void ChainedChunks_Validate_Ok()
        {
            var issues = new List<string>(); var res = ThreeChunks().Validate(issues);
            Assert.IsTrue(res.IsOk, string.Join("; ", issues));
        }

        [Test] public void Basics_CountLengthInfo()
        {
            var s = ThreeChunks(); Assert.AreEqual(3, s.ChunkCount); Assert.AreEqual(450f, s.TotalLengthMeters, 1.5f);
            var i = s.GetChunk(1); Assert.IsTrue(i.IsOk); Assert.AreEqual("c1", i.Value.Id); Assert.AreEqual(2, i.Value.StopCount);
            Assert.AreEqual(ErrorCode.NotFound, s.GetChunk(3).Code); Assert.AreEqual(ErrorCode.NotFound, s.GetChunk(-1).Code);
        }

        [Test] public void Sample_ClampsAndIsDeterministic()
        {
            var s = ThreeChunks();
            Assert.AreEqual(s.Sample(0, 0f).Position, s.Sample(-5, -1f).Position); Assert.AreEqual(s.Sample(2, 1f).Position, s.Sample(99, 7f).Position);
            Assert.AreEqual(s.Sample(1, 0.37f).Position, s.Sample(1, 0.37f).Position);
            Assert.DoesNotThrow(() => s.Sample(0, float.NaN));
            var mid = s.Sample(0, 0.5f); Assert.AreEqual(75f, mid.Position.Z, 0.01f); Assert.AreEqual(1f, mid.Tangent.Z, 1e-4f);
        }

        [Test] public void ChunkBoundary_Is_Continuous_WithinSpec()
        {
            var s = ThreeChunks();
            for (int i = 0; i < 2; i++)
            {
                var a = s.Sample(i, 1f); var b = s.Sample(i + 1, 0f);
                Assert.Less(Math.Sqrt((a.Position - b.Position).SqrMagnitude), 0.01);
            }
        }

        [Test] public void Stops_AreAscending_AndInRange()
        {
            var st = ThreeChunks().StopPositions(1); Assert.AreEqual(2, st.Count); Assert.Less(st[0], st[1]);
        }

        [Test] public void Streaming_IsIdempotent()
        {
            var s = ThreeChunks(); Assert.IsFalse(s.IsLoaded(1)); Assert.IsTrue(s.EnsureLoaded(1).IsOk); Assert.IsTrue(s.EnsureLoaded(1).IsOk); Assert.IsTrue(s.IsLoaded(1));
            s.Release(1); s.Release(1); Assert.IsFalse(s.IsLoaded(1)); Assert.AreEqual(ErrorCode.NotFound, s.EnsureLoaded(9).Code);
        }

        [Test] public void Validator_Catches_Gap_Length_Stops_Duplicates()
        {
            var good = ChunkYaml.Parse("id: g\nstart: [0,0,0]\ngenerate:\n  kind: straight\n").Value;
            var far = ChunkYaml.Parse("id: g\nstart: [0,0,155]\ngenerate:\n  kind: straight\nstops: [0.8, 0.2]\n").Value;     // duplicate id, 5 m gap, bad stop order
            var shortC = new ChunkData { Id = "s", Stage = 1, Points = new[] { new Float3(0, 0, 305), new Float3(0, 0, 400) }, Stops = new float[0] };
            var issues = new List<string>(); var res = new RouteSource("bad", new[] { good, far, shortC }).Validate(issues);
            Assert.IsFalse(res.IsOk);
            StringAssert.Contains("duplicate id", string.Join("|", issues)); StringAssert.Contains("gap", string.Join("|", issues));
            StringAssert.Contains("ascending", string.Join("|", issues)); StringAssert.Contains("length", string.Join("|", issues));
        }

        [Test] public void Validator_Catches_TangentBreak()
        {
            var a = ChunkYaml.Parse("id: a\nstart: [0,0,0]\ngenerate:\n  kind: straight\n").Value;
            var b = ChunkYaml.Parse("id: b\nstart: [0,0,150]\nheading_degrees: 10\ngenerate:\n  kind: straight\n").Value;
            var issues = new List<string>(); Assert.IsFalse(new RouteSource("t", new[] { a, b }).Validate(issues).IsOk);
            StringAssert.Contains("tangent break", string.Join("|", issues));
        }

        [Test] public void Validator_Rejects_NaN_And_EmptyRoute()
        {
            var nan = new ChunkData { Id = "n", Points = new[] { new Float3(float.NaN, 0, 0), new Float3(0, 0, 1) }, Stops = new float[0] };
            var i1 = new List<string>(); Assert.IsFalse(new RouteSource("t", new[] { nan }).Validate(i1).IsOk);
            var i2 = new List<string>(); Assert.IsFalse(new RouteSource("t", new ChunkData[0]).Validate(i2).IsOk);
        }

        [Test] public void SampleFiles_OnDisk_Bake_AndValidate()
        {
            string dir = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "Routes", "Samples"));
            var files = Directory.GetFiles(dir, "*.yaml"); Array.Sort(files, StringComparer.Ordinal);
            var texts = new List<string>(); foreach (var f in files) if (!f.EndsWith(".chunk.yaml")) texts.Add(File.ReadAllText(f));
            Assert.AreEqual(3, texts.Count, "three sample chunks");
            var baked = RouteBaker.BakeSpecs(texts); Assert.IsTrue(baked.IsOk, baked.Detail);
            var issues = new List<string>(); Assert.IsTrue(new RouteSource("samples", baked.Value).Validate(issues).IsOk, string.Join("; ", issues));
        }
    }
}