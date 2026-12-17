// G02 comic post effect: halftone shading of dark areas plus a damage vignette, for URP's Full Screen Pass Renderer Feature.
// CANDIDATE awaiting owner approval and OFF by default: a full-screen pass costs fill rate, so it must be measured on min-spec before use.
// _Damage (0..1) is meant to be driven by a script while the crew is hurt; at 0 and _Strength 0 the pass returns the source unchanged.
Shader "TerribleTransit/ComicHalftone"
{
    Properties
    {
        _CellPx ("Dot cell size (pixels)", Range(3,24)) = 8
        _Strength ("Halftone strength", Range(0,1)) = 0.35
        _DotColor ("Dot colour", Color) = (0.12,0.08,0.2,1)
        _Damage ("Damage vignette", Range(0,1)) = 0
        _DamageColor ("Damage colour", Color) = (0.85,0.1,0.1,1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off
        Pass
        {
            Name "ComicHalftone"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _CellPx;
                half _Strength;
                half4 _DotColor;
                half _Damage;
                half4 _DamageColor;
            CBUFFER_END

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                half lum = dot(src.rgb, half3(0.299h, 0.587h, 0.114h));

                // dots on a grid turned 45 degrees; radius grows as the picture gets darker
                float2 px = uv * _ScreenParams.xy;
                const float c = 0.70710678, s = 0.70710678;
                float2 g = float2(c * px.x + s * px.y, -s * px.x + c * px.y) / _CellPx;
                float2 cell = frac(g) - 0.5;
                half radius = (1.0h - lum) * 0.75h;
                half dots = smoothstep(radius, radius - 0.12h, length(cell));
                half3 col = lerp(src.rgb, _DotColor.rgb, dots * _Strength * saturate(1.2h - lum * 1.5h));

                // damage: red frame that breaks into the same dots
                float2 e = uv - 0.5;
                half edge = saturate((length(e) - 0.28) * 2.0) * _Damage;
                half dmg = edge * lerp(1.0h, dots, 0.5h);
                col = lerp(col, _DamageColor.rgb, saturate(dmg));
                return half4(col, src.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
