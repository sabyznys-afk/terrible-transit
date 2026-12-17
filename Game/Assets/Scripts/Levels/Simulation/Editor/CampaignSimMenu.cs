using UnityEditor;
using UnityEngine;

namespace TerribleTransit.Levels.Simulation
{
    /// <summary>Editor menu for the campaign simulator. The same sources run in CI through Tests/Balance.DotNet.</summary>
    public static class CampaignSimMenu
    {
        [MenuItem("Terrible Transit/Balance/Run campaign simulator")]
        public static void Run()
        {
            CampaignReport report;
            try { report = CampaignReport.Make(CampaignReport.DefaultRuns, p => EditorUtility.DisplayProgressBar("Campaign simulator", "levels", p)); }
            finally { EditorUtility.ClearProgressBar(); }
            var violations = report.Violations();
            if (violations.Count == 0) Debug.Log(report.Table() + "Gate: pass");
            else Debug.LogError(report.Table() + "Gate: FAIL\n" + string.Join("\n", violations));
        }
    }
}
