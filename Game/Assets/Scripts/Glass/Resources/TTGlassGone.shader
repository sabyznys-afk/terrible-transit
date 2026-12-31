// Draws nothing: put in the material slot of glass that has broken out of a mesh. In Resources, so player builds keep it.
Shader "TerribleTransit/GlassGone"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            ZWrite Off
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert() : SV_POSITION { return float4(0, 0, 0, 0); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
