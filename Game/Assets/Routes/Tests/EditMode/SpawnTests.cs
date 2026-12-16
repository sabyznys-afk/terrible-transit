using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Routes.Tests
{
    public class SpawnTests
    {
        static readonly string[] Routes = { "Stage1/RouteA_DowntownLoop", "Stage1/RouteB_HillRoad", "Stage2/RouteC_Harbour", "Stage2/RouteD_Ridge", "Stage3/RouteE_Quarry", "Stage4/RouteF_Intercity" };
        static readonly ISpawnAssetRegistry Reg = SpawnAssetRegistry.Placeholder();

        static string Dir(string name) => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "Routes", name));

        static RouteSource LoadRoute(string name)
        {
            var files = Directory.GetFiles(Dir(name), "*.yaml"); Array.Sort(files, StringComparer.Ordinal);
            var baked = RouteBaker.BakeSpecs(files.Select(File.ReadAllText).ToList()); Assert.IsTrue(baked.IsOk, baked.Detail); return new RouteSource(name, baked.Value);
        }

        // synthetic 2-chunk straight route (stop at 0.5) for the broken fixtures
        static RouteSource Synthetic(Action<List<ChunkData>> tweak = null)
        {
            var specs = new[] { "id: a\nstage: 1\nstart: [0,0,0]\nheading_degrees: 0\ngenerate:\n  kind: straight\nstops: [0.5]\n", "id: b\nstage: 1\ngenerate:\n  kind: straight\nstops: [0.5]\n" };
            var baked = RouteBaker.BakeSpecs(specs); Assert.IsTrue(baked.IsOk, baked.Detail); tweak?.Invoke(baked.Value); return new RouteSource("syn", baked.Value);
        }

        static SpawnTable Good(string id)
        {
            var t = new SpawnTable { ChunkId = id }; t.Collision.Add(new CollisionSpan(0, 150));
            t.Spawns.Add(new Spawn { Kind = "stop", T = 0.5f, Lateral = 5.5f, Radius = 1.5f, Asset = "stop_shelter" });
            t.Spawns.Add(new Spawn { Kind = "pedestrian", T = 0.45f, Lateral = 6.3f, Radius = 0.5f, Asset = "ped_commuter" });
            return t;
        }
        static List<SpawnTable> GoodTables() => new List<SpawnTable> { Good("a"), Good("b") };

        static List<SpawnIssue> Run(RouteSource r, List<SpawnTable> tables, ISpawnAssetRegistry reg = null)
        {
            var issues = new List<SpawnIssue>(); var res = SpawnValidator.Validate(r, tables, reg ?? Reg, issues);
            Assert.AreEqual(issues.Count == 0, res.IsOk); return issues;
        }
        static void Expect(List<SpawnIssue> issues, SpawnRule rule, string chunk, int index, string messagePart)
        {
            var hit = issues.FirstOrDefault(i => i.Rule == rule && i.ChunkId == chunk && i.SpawnIndex == index);
            Assert.IsNotNull(hit, "expected " + rule + " on " + chunk + " #" + index + " but got:\n" + string.Join("\n", issues));
            StringAssert.Contains(messagePart, hit.Message);
        }

        // ---------- regression fixtures: the authored routes ----------
        [TestCaseSource(nameof(Routes))] public void Authored_Route_SpawnTables_Are_Valid(string name)
        {
            var r = LoadRoute(name); var tables = SpawnTableLoader.LoadDirectory(Dir(name)); Assert.IsTrue(tables.IsOk, tables.Detail);
            Assert.AreEqual(name.StartsWith("Stage4/") ? 20 : 12, tables.Value.Count);
            var issues = new List<SpawnIssue>(); var res = SpawnValidator.Validate(r, tables.Value, Reg, issues);
            Assert.IsTrue(res.IsOk, string.Join("\n", issues));
            foreach (var t in tables.Value) { Assert.IsTrue(t.Spawns.Any(s => s.Kind == "stop")); Assert.IsTrue(t.Spawns.Any(s => s.Kind == "pedestrian")); }
        }

        [TestCaseSource(nameof(Routes))] public void Authored_Tables_RoundTrip_Through_Writer(string name)
        {
            foreach (var t in SpawnTableLoader.LoadDirectory(Dir(name)).Value)
            {
                var text = SpawnYaml.Write(t); var back = SpawnYaml.Parse(text); Assert.IsTrue(back.IsOk, back.Detail);
                Assert.AreEqual(text, SpawnYaml.Write(back.Value));
            }
        }

        [Test] public void Authored_Table_Missing_For_A_Chunk_Fails()
        {
            var r = LoadRoute(Routes[0]); var tables = SpawnTableLoader.LoadDirectory(Dir(Routes[0])).Value; var dropped = tables[3].ChunkId; tables.RemoveAt(3);
            Expect(Run(r, tables), SpawnRule.MissingTable, dropped, -1, "no spawn table");
        }

        // ---------- baseline + one broken fixture per rule ----------
        [Test] public void Synthetic_Baseline_Passes() => Assert.IsEmpty(Run(Synthetic(), GoodTables()));

        [Test] public void Rule_UnknownKind()
        {
            var t = GoodTables(); t[0].Spawns.Add(new Spawn { Kind = "dragon", T = 0.1f, Lateral = 6, Radius = 0.5f });
            Expect(Run(Synthetic(), t), SpawnRule.UnknownKind, "a", 2, "unknown spawn kind 'dragon'");
        }
        [Test] public void Rule_UnknownAsset()
        {
            var t = GoodTables(); t[1].Spawns.Add(new Spawn { Kind = "prop", T = 0.1f, Lateral = -6.8f, Radius = 0.3f, Asset = "not_an_asset" });
            Expect(Run(Synthetic(), t), SpawnRule.UnknownAsset, "b", 2, "unknown asset 'not_an_asset'");        }
        [Test] public void Null_Registry_Skips_Asset_Check()
        {
            var t = GoodTables(); t[1].Spawns.Add(new Spawn { Kind = "prop", T = 0.1f, Lateral = -6.8f, Radius = 0.3f, Asset = "not_an_asset" });
            var issues = new List<SpawnIssue>(); SpawnValidator.Validate(Synthetic(), t, null, issues); Assert.IsFalse(issues.Any(i => i.Rule == SpawnRule.UnknownAsset));
        }
        [Test] public void Rule_OutOfBounds_T()
        {
            var t = GoodTables(); t[0].Spawns.Add(new Spawn { Kind = "prop", T = 1.2f, Lateral = -6.8f, Radius = 0.3f });
            Expect(Run(Synthetic(), t), SpawnRule.OutOfBoundsT, "a", 2, "outside 0..1");
        }
        [Test] public void Rule_OutOfBounds_Lateral()
        {
            var t = GoodTables(); t[0].Spawns.Add(new Spawn { Kind = "prop", T = 0.2f, Lateral = -9.5f, Radius = 0.3f });
            Expect(Run(Synthetic(), t), SpawnRule.OutOfBoundsLateral, "a", 2, "beyond road half-width");
        }
        [Test] public void Rule_Overlap_Same_Class_But_Not_Different_Class()
        {
            var t = GoodTables(); t[0].Spawns.Add(new Spawn { Kind = "pedestrian", T = 0.45f, Lateral = 6.6f, Radius = 0.5f });
            Expect(Run(Synthetic(), t), SpawnRule.Overlap, "a", 2, "overlaps spawn #1");
            var ok = GoodTables(); ok[0].Spawns.Add(new Spawn { Kind = "prop", T = 0.45f, Lateral = 6.3f, Radius = 0.5f });   // same place, different class: allowed
            Assert.IsEmpty(Run(Synthetic(), ok));
            ok[0].Spawns[2].Class = "pedestrian"; Expect(Run(Synthetic(), ok), SpawnRule.Overlap, "a", 2, "class 'pedestrian'");
        }
        [Test] public void Rule_BlocksDriveLane_Without_Bypass()
        {
            var t = GoodTables(); t[0].Spawns.Add(new Spawn { Kind = "obstacle", T = 0.2f, Lateral = 0.5f, Radius = 1.0f });
            Expect(Run(Synthetic(), t), SpawnRule.BlocksDriveLane, "a", 2, "without bypass");
            t[0].Spawns[2].Bypass = true;   // road is 8 m wide: bus fits beside it, so the bypass claim holds
            Assert.IsEmpty(Run(Synthetic(), t));
        }
        [Test] public void Rule_StopMismatch_Position_And_Count()
        {
            var t = GoodTables(); t[0].Spawns[0].T = 0.7f;
            Expect(Run(Synthetic(), t), SpawnRule.StopMismatch, "a", 0, "ChunkInfo stop is at t=0.5");
            var t2 = GoodTables(); t2[1].Spawns.RemoveAt(0);
            Expect(Run(Synthetic(), t2), SpawnRule.StopMismatch, "b", -1, "StopCount 1");
        }
        [Test] public void Rule_ChunkTransition_Gap()
        {
            var r = Synthetic(c => { var p = c[1].Points; for (int i = 0; i < p.Length; i++) p[i] = new Float3(p[i].X + 0.05f, p[i].Y, p[i].Z); });
            Expect(Run(r, GoodTables()), SpawnRule.ChunkTransition, "b", -1, "position gap");
        }
        [Test] public void Rule_ChunkTransition_TangentBreak()
        {
            var r = Synthetic(c =>
            {   // chunk b leaves the shared point at ~5 degrees to the right
                var p = c[1].Points; var o = p[0]; float s = MathF.Sin(5f * MathF.PI / 180f), co = MathF.Cos(5f * MathF.PI / 180f);
                for (int i = 0; i < p.Length; i++) { float dx = p[i].X - o.X, dz = p[i].Z - o.Z; p[i] = new Float3(o.X + dx * co + dz * s, p[i].Y, o.Z - dx * s + dz * co); }
            });
            Expect(Run(r, GoodTables()), SpawnRule.ChunkTransition, "b", -1, "tangent break");
        }
        [Test] public void Rule_MissingCollision()
        {
            var t = GoodTables(); t[0].Collision.Clear();
            Expect(Run(Synthetic(), t), SpawnRule.MissingCollision, "a", -1, "declared none");
            var t2 = GoodTables(); t2[1].Collision.Clear(); t2[1].Collision.Add(new CollisionSpan(0, 120));
            Expect(Run(Synthetic(), t2), SpawnRule.MissingCollision, "b", -1, "0..120 m");
            var t3 = GoodTables(); t3[1].Collision.Clear(); t3[1].Collision.Add(new CollisionSpan(0, 80)); t3[1].Collision.Add(new CollisionSpan(80, 150));
            Assert.IsEmpty(Run(Synthetic(), t3));   // contiguous spans cover the chunk
        }
        [Test] public void Rule_NoNavigation_Drivable()
        {
            var t = GoodTables();   // two bypass-declared obstacles leave only 1.5 m of road at 40 m
            t[0].Spawns.Add(new Spawn { Kind = "obstacle", T = 0.27f, Lateral = -2.5f, Radius = 2.0f, Bypass = true });
            t[0].Spawns.Add(new Spawn { Kind = "obstacle", T = 0.27f, Lateral = 2.5f, Radius = 2.0f, Bypass = true, Class = "obstacle_b" });
            Expect(Run(Synthetic(), t), SpawnRule.NoNavigation, "a", -1, "drivable corridor");
        }
        [Test] public void Rule_NoNavigation_Walkable()
        {
            var t = GoodTables();
            t[0].Spawns.Add(new Spawn { Kind = "prop", T = 0.6f, Lateral = 6f, Radius = 2f, HasBlocking = true, BlockingFlag = true });
            Assert.IsEmpty(Run(Synthetic(), t));   // one sidewalk still open
            t[0].Spawns.Add(new Spawn { Kind = "prop", T = 0.6f, Lateral = -6f, Radius = 2f, HasBlocking = true, BlockingFlag = true });
            Expect(Run(Synthetic(), t), SpawnRule.NoNavigation, "a", -1, "walkable corridor");
        }
        [Test] public void Rule_NoPassengerSpawn()
        {
            var t = GoodTables(); t[0].Spawns.RemoveAt(1);
            Expect(Run(Synthetic(), t), SpawnRule.NoPassengerSpawn, "a", -1, "no pedestrian");
        }
        [Test] public void Rule_UnknownChunk_Duplicate_And_BadNumber()
        {
            var t = GoodTables(); t.Add(Good("zzz")); t.Add(Good("a"));
            var issues = Run(Synthetic(), t); Expect(issues, SpawnRule.UnknownChunk, "zzz", -1, "not in the route"); Expect(issues, SpawnRule.DuplicateTable, "a", -1, "duplicate");
            var n = GoodTables(); n[0].Spawns.Add(new Spawn { Kind = "prop", T = float.NaN, Lateral = 1, Radius = 1 });
            Expect(Run(Synthetic(), n), SpawnRule.BadNumber, "a", 2, "finite");
        }

        // ---------- parser ----------
        [Test] public void Parser_Reads_Fields_And_Defaults()
        {
            var r = SpawnYaml.Parse("chunk: x\ncollision: [0, 75]\ncollision: [75, 150]\nspawns:\n  - {kind: obstacle, t: 0.5, lateral: -3, radius: 1, asset: car_parked, bypass: true}\n  - {kind: prop, t: 0.1, lateral: 2, blocking: true}\n");
            Assert.IsTrue(r.IsOk, r.Detail); var t = r.Value; Assert.AreEqual(2, t.Collision.Count); Assert.AreEqual(8f, t.HalfWidth);
            Assert.IsTrue(t.Spawns[0].IsBlocking); Assert.IsTrue(t.Spawns[0].Bypass); Assert.IsTrue(t.Spawns[1].IsBlocking); Assert.AreEqual("prop", t.Spawns[1].ExclusionClass);
        }
        [TestCase("")] [TestCase("chunk: x\nspawns:\n  - kind: stop")] [TestCase("chunk: x\nbogus: 1")] [TestCase("chunk: x\nspawns:\n  - {kind: stop, t: abc, lateral: 1}")]
        [TestCase("chunk: x\nspawns:\n  - {kind: stop, lateral: 1}")] [TestCase("- {kind: stop}")] [TestCase("chunk: x\ncollision: [1]")]
        public void Parser_Rejects_Bad_Input_Without_Throwing(string text) => Assert.IsFalse(SpawnYaml.Parse(text).IsOk);
        [Test] public void Parser_Null_Is_Error() => Assert.IsFalse(SpawnYaml.Parse(null).IsOk);

        // ---------- fuzz ----------
        static readonly string[] Kinds = { "stop", "pedestrian", "obstacle", "prop", "hazard", "", null, "weird" };
        static float RandF(Random rnd, float scale)
        {
            switch (rnd.Next(12)) { case 0: return float.NaN; case 1: return float.PositiveInfinity; case 2: return float.NegativeInfinity; case 3: return float.MaxValue; case 4: return -scale; default: return (float)(rnd.NextDouble() * 2 - 0.5) * scale; }
        }

        [Test] public void Fuzz_Random_Tables_Never_Throw()
        {
            var rnd = new Random(20240411); var route = Synthetic(); int failures = 0;
            for (int iter = 0; iter < 400; iter++)
            {
                var tables = new List<SpawnTable>();
                int nt = rnd.Next(0, 4);
                for (int k = 0; k < nt; k++)
                {
                    var t = new SpawnTable { ChunkId = rnd.Next(5) == 0 ? null : (rnd.Next(2) == 0 ? "a" : "b") };
                    if (rnd.Next(6) == 0) { t.HalfWidth = RandF(rnd, 10); t.RoadHalfWidth = RandF(rnd, 6); t.LaneHalfWidth = RandF(rnd, 3); t.LaneCenter = RandF(rnd, 3); }
                    if (rnd.Next(8) == 0) t.Collision = null; else for (int c = rnd.Next(0, 3); c > 0; c--) t.Collision.Add(new CollisionSpan(RandF(rnd, 150), RandF(rnd, 150)));
                    if (rnd.Next(10) == 0) t.Spawns = null;
                    else
                    {
                        int ns = rnd.Next(10) == 0 ? rnd.Next(400, 700) : rnd.Next(0, 25);
                        for (int s = 0; s < ns; s++)
                            t.Spawns.Add(rnd.Next(30) == 0 ? null : new Spawn { Kind = Kinds[rnd.Next(Kinds.Length)], T = RandF(rnd, 1.3f), Lateral = RandF(rnd, 10), Radius = RandF(rnd, 3),
                                Asset = rnd.Next(3) == 0 ? "stop_shelter" : (rnd.Next(2) == 0 ? null : "zz"), Class = rnd.Next(5) == 0 ? "c" + rnd.Next(2) : null, HasBlocking = rnd.Next(3) == 0, BlockingFlag = rnd.Next(2) == 0, Bypass = rnd.Next(2) == 0 });
                    }
                    tables.Add(t);
                }
                var issues = new List<SpawnIssue>();
                try { SpawnValidator.Validate(rnd.Next(20) == 0 ? null : route, tables, rnd.Next(2) == 0 ? Reg : null, issues); }
                catch (Exception e) { failures++; Assert.Fail("iteration " + iter + " threw " + e); }
                Assert.IsFalse(issues.Any(i => i.Rule == SpawnRule.Internal && i.Message != "route is null"), "internal error: " + string.Join("\n", issues.Where(i => i.Rule == SpawnRule.Internal)));
            }
            Assert.AreEqual(0, failures);
        }

        [Test] public void Fuzz_Random_Text_Never_Throws_Parser()
        {
            var rnd = new Random(77); const string alphabet = "chunk:spawns-{}[], \n\t#0123456789.-+eNaInfkindtlateralradius=";
            for (int i = 0; i < 2000; i++)
            {
                var sb = new System.Text.StringBuilder(); int n = rnd.Next(0, 160); for (int k = 0; k < n; k++) sb.Append(alphabet[rnd.Next(alphabet.Length)]);
                Assert.DoesNotThrow(() => SpawnYaml.Parse(sb.ToString()));
            }
            // mutated valid text
            var good = SpawnYaml.Write(Good("a"));
            for (int i = 0; i < 500; i++)
            {
                var chars = good.ToCharArray(); for (int m = rnd.Next(1, 6); m > 0; m--) chars[rnd.Next(chars.Length)] = alphabet[rnd.Next(alphabet.Length)];
                var text = new string(chars); Assert.DoesNotThrow(() => { var r = SpawnYaml.Parse(text); if (r.IsOk) SpawnValidator.Validate(Synthetic(), new[] { r.Value }, Reg, null); });
            }
        }
    }
}
