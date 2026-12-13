// Tinted toy glass: see-through head on, reflective at a slant, with drops and running streaks in the rain.
Shader "TerribleTransit/ToyboxGlass"
{
    Properties
    {
        _BaseMap ("Palette", 2D) = "white" {}
        _BaseColor ("Tint and opacity", Color) = (0.55, 0.72, 0.8, 0.22)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.93
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #define _SURFACE_TYPE_TRANSPARENT
            #define _ALPHAPREMULTIPLY_ON 1
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ToyboxCommon.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _Smoothness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = input.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // x: how much water covers this point of the pane, yz: the drop's slope
            float3 Water(float2 uv)
            {
                float2 grid = uv * float2(22.0, 16.0), cell = floor(grid), local = frac(grid) - 0.5;
                float2 d = local - (float2(TT_Hash(cell), TT_Hash(cell + 5.2)) - 0.5) * 0.5;
                float drop = TT_Hash(cell + 9.4) > 0.55 ? saturate(1.0 - length(d) * 5.0) : 0.0;
                // streaks: a few columns where water runs down, with a bright head
                float column = floor(uv.x * 14.0), seed = TT_Hash(float2(column, 1.0));
                float head = frac(uv.y * 0.7 + _Time.y * (0.15 + seed * 0.35) + seed * 7.0);
                float across = saturate(1.0 - abs(frac(uv.x * 14.0) - 0.5) * 7.0);
                float streak = seed > 0.6 ? across * saturate(1.0 - head * 4.0) : 0.0;
                return float3(saturate(drop + streak), d * drop * 4.0);
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                half4 tint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float dist = length(_WorldSpaceCameraPos - i.positionWS);
                float smooth = _Smoothness;
                float alpha = tint.a;
                float fresnel = pow(1.0 - saturate(abs(dot(n, view))), 3.6);
                alpha = saturate(alpha + fresnel * 0.60);
                tint.rgb = lerp(tint.rgb, half3(0.84, 0.91, 0.97), fresnel * 0.35);

                // drops sit in the pane's own coordinates so they travel with a moving bus
                float dropKeep = saturate(1.0 - dist / 35.0);
                if (_TT_Rain > 0.01 && abs(n.y) < 0.8 && dropKeep > 0.01 && !TT_Sheltered(i.positionWS + normalize(i.normalWS) * 0.08))
                {
                    float3 w = Water(TT_Planar(i.positionOS, n));
                    float amount = w.x * _TT_Rain * dropKeep;
                    alpha = saturate(alpha + amount * 0.38);
                    tint.rgb = lerp(tint.rgb, half3(0.86, 0.91, 0.95), amount * 0.72);
                    n = normalize(n + float3(w.y, w.z, w.y) * _TT_Rain * dropKeep * 0.45);
                }

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = n;
                input.viewDirectionWS = view;
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.fogCoord = i.fog;
                input.bakedGI = SampleSH(n);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);

                SurfaceData data = (SurfaceData)0;
                data.albedo = tint.rgb;
                data.smoothness = smooth;
                data.occlusion = 1;
                data.normalTS = half3(0, 0, 1);
                data.alpha = alpha;

                half4 colour = UniversalFragmentPBR(input, data);
                // premultiplied: the haze is weighted by the pane's own opacity
                if (_TT_AirNear.a <= 0.0) colour.rgb = MixFog(colour.rgb, input.fogCoord);
                else if (unity_OrthoParams.w <= 0.5)
                {
                    float veil; float3 air;
                    TT_Air(i.positionWS, veil, air);
                    colour.rgb = lerp(colour.rgb, air * alpha, veil);
                }
                return half4(colour.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
