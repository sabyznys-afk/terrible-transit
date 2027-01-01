// Additive light on the road: lamp reflections on a wet street (_Cone 0) and the head lamps' beam at night (_Cone 1).
// uv.x across, uv.y from the lamp outwards.
Shader "TerribleTransit/FxGlow"
{
    Properties
    {
        [HDR] _Color ("Colour and strength", Color) = (1, 1, 1, 0.5)
        _Cone ("Beam shape", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-40" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Cone;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float x = abs(i.uv.x * 2.0 - 1.0), v = i.uv.y;
                float shape;
                if (_Cone > 0.5)
                {
                    float wide = x / (0.25 + 0.75 * v);
                    shape = saturate(1.0 - wide * wide) * smoothstep(0.0, 0.1, v) * (1.0 - v);
                }
                else
                {
                    float soft = saturate(1.0 - x * x);
                    shape = soft * soft * smoothstep(0.0, 0.08, v) * (1.0 - v) * (1.0 - v) * (0.45 + 0.9 * Noise(i.positionWS.xz * 3.5));
                }
                shape *= saturate((140.0 - distance(_WorldSpaceCameraPos, i.positionWS)) / 60.0);
                return half4(_Color.rgb, saturate(shape * _Color.a));
            }
            ENDHLSL
        }
    }
}
