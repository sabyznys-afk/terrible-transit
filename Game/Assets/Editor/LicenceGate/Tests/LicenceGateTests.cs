using System.IO;
using System.Linq;
using NUnit.Framework;

namespace TerribleTransit.Build.Tests
{
    /// <summary>A player build fails when it packed an asset the licence log holds back or bars (and when that cannot be told).</summary>
    public class LicenceGateTests
    {
        const string Log = @"{ ""rows"": [
            { ""id"": ""ok"", ""status"": ""ok_not_legally_reviewed"", ""path_globs"": [""Art/Bus/**""] },
            { ""id"": ""rocks"", ""status"": ""held_back"", ""path_globs"": [""Art/Rocks/**""] },
            { ""id"": ""ai"", ""status"": ""blocked"", ""path_globs"": [""**/*flux*"", ""Art/AI/**""] } ] }";

        [Test] public void Cleared_Assets_Pass()
            => Assert.IsEmpty(LicenceGate.Check(Log, new[] { "Assets/Art/Bus/bus.fbx", "Assets/Scenes/Demo.unity", "Resources/unity_builtin_extra", "" }));

        [Test] public void A_Held_Back_Asset_Fails_And_Is_Named_With_Its_Row()
        {
            var found = LicenceGate.Check(Log, new[] { "Assets/Art/Bus/bus.fbx", "Assets/Art/Rocks/a/b.png", "Assets/Art/Rocks/a/b.png" });
            Assert.AreEqual(1, found.Count, "one line per file");
            StringAssert.Contains("rocks", found[0]);
            StringAssert.Contains("Assets/Art/Rocks/a/b.png", found[0]);
        }

        [TestCase("Assets/flux.png")]
        [TestCase("Assets/Art/Bus/deep/My_FLUX_01.png")]
        [TestCase("Assets/Art/AI/x.fbx")]
        public void A_Blocked_Asset_Fails_Even_Inside_A_Cleared_Folder(string path)
            => Assert.AreEqual(1, LicenceGate.Check(Log, new[] { path }).Count);

        [Test] public void Assets_Of_Packages_Are_Not_The_Logs_Business()
            => Assert.IsEmpty(LicenceGate.Check(Log, new[] { "Assets/a.png", "Packages/com.unity.x/flux.png" }));

        [Test] public void A_Report_Without_Project_Assets_Fails()
        {
            Assert.IsNotEmpty(LicenceGate.Check(Log, new string[0]));
            Assert.IsNotEmpty(LicenceGate.Check(Log, new[] { "Resources/unity_builtin_extra" }));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("not json")]
        [TestCase("{}")]
        [TestCase(@"{ ""rows"": [] }")]
        [TestCase(@"{ ""rows"": [ { ""id"": ""x"", ""status"": ""held-back"", ""path_globs"": [""a/**""] } ] }")]
        [TestCase(@"{ ""rows"": [ { ""id"": ""x"", ""status"": ""held_back"" } ] }")]
        public void A_Log_That_Cannot_Be_Read_Fails(string log)
            => Assert.IsNotEmpty(LicenceGate.Check(log, new[] { "Assets/a.png" }));

        [Test] public void The_Projects_Own_Log_Is_Read_And_Holds_Its_Held_Back_Art()
        {
            var log = File.ReadAllText("../Documentation/ASSET_LICENCE_LOG.json");      // tests run in the project folder
            Assert.IsEmpty(LicenceGate.Check(log, new[] { "Assets/Art/WN/CityBus14/any.fbx" }));
            var found = LicenceGate.Check(log, new[] { "Assets/Art/WN/Rocks/Rock_Slab.fbx", "Assets/Art/WN/Potemkin/TT_WN_Potemkin_StreetCorner.fbx" });
            Assert.AreEqual(2, found.Count, string.Join("\n", found.ToArray()));
        }
    }
}
