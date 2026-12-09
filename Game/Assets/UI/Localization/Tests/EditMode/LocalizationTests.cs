using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TerribleTransit.Contracts;

namespace TerribleTransit.Localization.Tests
{
    public class LocalizationTests
    {
        static StringTable Load(string lang)
        {
            string p = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "UI", "Localization", "Tables", lang + ".txt"));
            var r = StringTable.Parse(lang, File.ReadAllText(p)); Assert.IsTrue(r.IsOk, r.Detail); return r.Value;
        }

        [Test] public void RealTables_PassLint() { var issues = StringTableLint.Check(Load("en"), new[] { Load("cs") }); Assert.IsEmpty(issues, string.Join("; ", issues)); }

        [Test] public void Lint_Catches_Missing_Extra_Placeholder_BadKey_Empty()
        {
            var en = StringTable.Parse("en", "a.one = x {0}\na.two = y\nBad = z\na.empty = \n").Value;
            var xx = StringTable.Parse("xx", "a.one = x\na.three = q\n").Value;
            var s = string.Join("|", StringTableLint.Check(en, new[] { xx }));
            StringAssert.Contains("bad key 'Bad'", s); StringAssert.Contains("empty value for a.empty", s); StringAssert.Contains("missing key a.two", s);
            StringAssert.Contains("placeholder mismatch in a.one", s); StringAssert.Contains("extra key a.three", s);
        }

        [Test] public void Service_Translates_FallsBack_AndMarksMissing()
        {
            var svc = new LocalizationService("en"); svc.Add(Load("en")); svc.Add(StringTable.Parse("cs", "menu.play = Hrat\n").Value);
            Assert.AreEqual("Play", svc.T("menu.play")); svc.Language = "cs";
            Assert.AreEqual("Hrat", svc.T("menu.play")); Assert.AreEqual("Quit", svc.T("menu.quit"), "falls back to en");
            Assert.AreEqual("[nope.key]", svc.T("nope.key")); Assert.AreEqual("[null]", svc.T(null));
            svc.Language = ""; Assert.AreEqual("en", svc.Language);
        }

        [Test] public void Parse_Handles_Escapes_Comments_And_Errors()
        {
            var t = StringTable.Parse("en", "# c\n\na.b = line1\\nline2 \\\\ done\n").Value; t.TryGet("a.b", out var v); Assert.AreEqual("line1\nline2 \\ done", v);
            Assert.AreEqual(ErrorCode.Malformed, StringTable.Parse("en", "no equals\n").Code);
            Assert.AreEqual(ErrorCode.Duplicate, StringTable.Parse("en", "a.b = 1\na.b = 2\n").Code);
            Assert.AreEqual(ErrorCode.InvalidArgument, StringTable.Parse("", "a.b = 1").Code); Assert.AreEqual(ErrorCode.InvalidArgument, StringTable.Parse("en", null).Code);
            Assert.Throws<ArgumentNullException>(() => new LocalizationService().Add(null));
        }
    }
}