using UnityEngine;

namespace TerribleTransit.Game
{
    /// <summary>
    /// Hands the Krea surface textures (DR-0031) to the Toybox shader as globals. The palette colour stays the hue: the
    /// shader divides each texture by its own average. Unattended runs keep the plain surfaces.
    /// </summary>
    static class KreaSurfaces
    {
        static readonly string[,] Maps =
        {
            { "_TTBrickMap", "tt_brick" }, { "_TTRenderMap", "tt_render" }, { "_TTAsphaltMap", "tt_asphalt" },
            { "_TTPavingMap", "tt_paving" }, { "_TTCobbleMap", "tt_cobbles" }, { "_TTTileMap", "tt_roof_tile" },
            { "_TTSlateMap", "tt_slate" },
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply()
        {
            Shader.SetGlobalFloat("_TTSurfaces", 0f);
            if (DemoGame.Unattended && System.Array.IndexOf(DemoGame.Args, ShowcaseRun.Switch) < 0) return;
            for (int i = 0; i < Maps.GetLength(0); i++)
            {
                var map = Resources.Load<Texture2D>("Krea/" + Maps[i, 1]);
                if (map == null) return;          // a missing file leaves every surface as it was
                Shader.SetGlobalTexture(Maps[i, 0], map);
            }
            Shader.SetGlobalFloat("_TTSurfaces", 1f);
        }
    }
}
