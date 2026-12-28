using NUnit.Framework;
using TerribleTransit.Levels.Simulation;

namespace TerribleTransit.Levels.EditModeTests
{
    /// <summary>The balance simulator has to know about trouble on board, or the gate passes levels that are harder than it says.</summary>
    public class CampaignIncidentTests
    {
        static (int settled, int ignored) Play(int level, Cohort cohort, int attempts = 12)
        {
            int settled = 0, ignored = 0;
            for (int k = 0; k < attempts; k++)
            {
                var a = CampaignSim.Run(level, 4, cohort, k);
                settled += a.IncidentsSettled; ignored += a.IncidentsIgnored;
            }
            return (settled, ignored);
        }

        [Test] public void Nothing_Happens_Without_Hazard_And_Something_Does_With_It()
        {
            Assert.AreEqual((0, 0), Play(1, Cohort.Average), "level 1 has no hazard");
            var hard = Play(14, Cohort.Skilled);
            Assert.Greater(hard.settled, 0, "a skilled crew settles what comes up");
        }

        [Test] public void A_Slower_Crew_Lets_More_Of_It_Slide()
        {
            var slow = Play(14, Cohort.Unskilled); var quick = Play(14, Cohort.Skilled);
            Assert.Greater(slow.ignored / (float)(slow.settled + slow.ignored), quick.ignored / (float)System.Math.Max(1, quick.settled + quick.ignored));
        }
    }
}
