using NUnit.Framework;

namespace TerribleTransit.Levels.Tests
{
    /// <summary>K08. The length is the rules' clean-run estimate, not a timed playthrough.</summary>
    public class DemoPlanTests
    {
        [Test] public void Demo_Is_Off_Unless_Asked_For()
        {
            Assert.IsFalse(DemoPlan.Requested(new[] { "TerribleTransit.exe" }));
            Assert.IsFalse(DemoPlan.Requested(null));
            Assert.IsTrue(DemoPlan.Requested(new[] { "TerribleTransit.exe", "-demo" }));
            Assert.IsFalse(DemoPlan.Switch.StartsWith("-tt"), "a -tt switch would mark the demo as an automated run");
        }

        [Test] public void Demo_Drives_Only_Stage_One_Routes()
        {
            Assert.AreEqual(5, DemoPlan.Shifts);
            foreach (var leg in DemoPlan.Legs) StringAssert.StartsWith("Stage1/", leg.Folder);
        }

        [Test] public void Five_Demo_Shifts_Are_About_An_Hour_Of_Driving_By_The_Estimate()
        {
            for (int crew = LevelRules.MinCrew; crew <= LevelRules.MaxCrew; crew++)
            {
                float clean = 0f;
                for (int n = 1; n <= DemoPlan.Shifts; n++) clean += LevelRules.For(n, crew, DemoPlan.Legs).CleanRunSec;
                Assert.That(clean / 60f, Is.InRange(50f, 65f), "crew " + crew);
            }
        }
    }
}
