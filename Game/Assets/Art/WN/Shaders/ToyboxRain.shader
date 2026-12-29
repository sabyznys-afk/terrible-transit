// Rain streaks, splashes and tyre spray: unlit, soft-edged, and hidden inside shelter volumes.
Shader "TerribleTransit/ToyboxRain"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.78, 0.85, 0.92, 0.45)
        [Toggle] _Ring ("Ring shape (splash)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #pragma target 3.5
            #include "ToyboxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Ring;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 colour : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 colour : COLOR; float3 positionWS : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.colour = input.colour * _BaseColor;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (TT_Sheltered(i.positionWS)) discard;
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                float shape = _Ring > 0.5 ? saturate(1.0 - abs(r - 0.75) * 5.0) : saturate(1.0 - abs(p.x)) * saturate(1.0 - abs(p.y));
                half4 c = i.colour;
                c.a *= shape;
                // a drop just in front of the camera would be stretched into a broad white column across the picture
                c.a *= smoothstep(1.5, 5.0, distance(_WorldSpaceCameraPos, i.positionWS));
                c.rgb *= 1.0 - 0.55 * _TT_Night;
                c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }
            ENDHLSL
        }
    }
}
