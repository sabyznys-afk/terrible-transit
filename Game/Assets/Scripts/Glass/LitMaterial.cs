using UnityEngine;

namespace TerribleTransit.Glass
{
    /// <summary>A plain lit material for things built in code. The pipeline's default material exists only in the editor, so the player
    /// must use a shader that ships with the game's own art.</summary>
    public static class LitMaterial
    {
        public const string ShaderName = "TerribleTransit/Toybox";

        public static Shader Shader => Shader.Find(ShaderName);

        public static Material New(Color colour)
        {
            var material = new Material(Shader);
            material.SetColor("_BaseColor", colour);
            return material;
        }
    }
}
