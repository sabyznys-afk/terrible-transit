using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Passengers.Tests
{
    public class RuleCardTests
    {
        static readonly string[] Ops = { "<", "<=", ">", ">=", "==", "!=" };
        static readonly float[] Values = { -100f, -5f, -1f, 0f, 0.5f, 1f, 2.5f, 5f, 100f };
        const float Threshold = 1f;

        static bool Oracle(string op, float v, float t) => op == "<" ? v < t : op == "<=" ? v <= t : op == ">" ? v > t : op == ">=" ? v >= t : op == "==" ? Math.Abs(v - t) < 1e-4f : Math.Abs(v - t) >= 1e-4f;

        // 6 ops x 9 values x 4 card shapes = 216 cases
        public static IEnumerable<TestCaseData> Cases()
        {
            foreach (var op in Ops) foreach (var v in Values) foreach (var shape in new[] { "want", "peeve", "want+peeve-ok", "want+peeve-hit" })
                yield return new TestCaseData(op, v, shape).SetName($"{shape} k {op} {Threshold} with k={v}");
        }

        [TestCaseSource(nameof(Cases))]
        public void Evaluates_AsOracle(string op, float value, string shape)
        {
            string txt = "card: c\n";
            bool hit = Oracle(op, value, Threshold), expected;
            switch (shape)
            {
                case "want": txt += $"want: k {op} {Threshold}\n"; expected = hit; break;
                case "peeve": txt += $"peeve: k {op} {Threshold}\n"; expected = !hit; break;
                case "want+peeve-ok": txt += $"want: k {op} {Threshold}\npeeve: other > 1000\n"; expected = hit; break;      // peeve key absent => never triggers
                default: txt += $"want: k {op} {Threshold}\npeeve: k {op} {Threshold}\n"; expected = false; break;               // same test as want and peeve can never both be fine
            }
            var r = RuleCardParser.Parse(txt); Assert.IsTrue(r.IsOk, r.Detail);
            var world = new Dictionary<string, float> { ["k"] = value };
            Assert.AreEqual(expected, r.Value[0].IsSatisfied(world));
        }

        [Test] public void EmptyCard_IsSatisfied_AndMissingWantFails()
        {
            Assert.IsTrue(new RuleCardData().IsSatisfied(new Dictionary<string, float>()));
            var c = RuleCardParser.Parse("card: c\nwant: x >= 0\n").Value[0];
            Assert.IsFalse(c.IsSatisfied(new Dictionary<string, float>())); Assert.IsFalse(c.IsSatisfied(null));
            Assert.IsFalse(c.IsSatisfied(new Dictionary<string, float> { ["x"] = float.NaN }));
        }

        [Test] public void MultipleWants_AllRequired_MultiplePeeves_AnyViolates()
        {
            var c = RuleCardParser.Parse("card: c\nwant: a > 0\nwant: b > 0\npeeve: p > 5\npeeve: q > 5\n").Value[0];
            bool S(float a, float b, float p, float q) => c.IsSatisfied(new Dictionary<string, float> { ["a"] = a, ["b"] = b, ["p"] = p, ["q"] = q });
            Assert.IsTrue(S(1, 1, 0, 0)); Assert.IsFalse(S(0, 1, 0, 0)); Assert.IsFalse(S(1, 0, 0, 0)); Assert.IsFalse(S(1, 1, 9, 0)); Assert.IsFalse(S(1, 1, 0, 9));
        }

        [TestCase(null, ErrorCode.InvalidArgument)]
        [TestCase("want: a > 1\n", ErrorCode.Malformed)]
        [TestCase("card: c\nwant: a >> 1\n", ErrorCode.Malformed)]
        [TestCase("card: c\nwant: a > x\n", ErrorCode.Malformed)]
        [TestCase("card: c\nwant: a > NaN\n", ErrorCode.Malformed)]
        [TestCase("card: c\nbogus: 1\n", ErrorCode.Malformed)]
        [TestCase("card: c\ncard: c\n", ErrorCode.Malformed)]
        [TestCase("card:\n", ErrorCode.Malformed)]
        [TestCase("card: c\nno colon here\n", ErrorCode.Malformed)]
        public void BadInput_ReturnsResult(string text, ErrorCode code) { var r = RuleCardParser.Parse(text); Assert.IsFalse(r.IsOk); Assert.AreEqual(code, r.Code); }

        [Test] public void All16ArchetypeCards_AreExpressibleInData()
        {
            string path = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "Scripts", "Passengers", "Cards", "archetypes.rulecards.txt"));
            var r = RuleCardParser.Parse(File.ReadAllText(path)); Assert.IsTrue(r.IsOk, r.Detail);
            Assert.AreEqual(16, r.Value.Count); Assert.AreEqual(16, r.Value.Select(c => c.ArchetypeId).Distinct().Count());
            foreach (var c in r.Value) { Assert.IsNotEmpty(c.Want); Assert.IsNotEmpty(c.Peeve); Assert.IsNotEmpty(c.Quirk); Assert.IsNotEmpty(c.WantAll); Assert.IsNotEmpty(c.PeeveAny); }
            foreach (var n in new[] { "carl", "gertrude", "zed", "brad", "stan", "sally", "chad", "karen", "ron_and_rhonda", "tina", "ian", "sid", "rita", "pete", "frank", "cathy" })
                Assert.IsTrue(r.Value.Any(c => c.CardId == n), "missing " + n);
        }

        [Test] public void CardImplements_IRuleCard() { IRuleCard c = RuleCardParser.Parse("card: c\nwant_key: w\n").Value[0]; Assert.AreEqual("w", c.Want); }
    }
}