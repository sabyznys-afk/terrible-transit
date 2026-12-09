using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TerribleTransit.EditorTools
{
    /// <summary>One-time, idempotent URP setup (T002). Run: Unity -batchmode -executeMethod TerribleTransit.EditorTools.UrpSetup.Run</summary>
    public static class UrpSetup
    {
        const string Dir = "Assets/Settings";
        const string RendererPath = Dir + "/UniversalRenderer.asset";
        const string PipelinePath = Dir + "/UniversalRP.asset";

        public static void Run()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets", "Settings");
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (rp == null)
            {
                var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                if (rd == null)
                {
                    rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(rd, RendererPath);
                }
                rp = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(rp, PipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = rp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = rp;
            }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();
            Debug.Log("UrpSetup: URP pipeline assigned: " + PipelinePath);
        }
    }
}