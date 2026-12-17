// G02 material/shader kit, toon surface. CANDIDATE awaiting owner approval; look and cost are unmeasured (no Unity run).
// Banded main light (3 tones), additional lights banded the same way, stepped highlight, rim, optional inverted-hull outline.
// SRP batcher compatible: every property used by HLSL is in one UnityPerMaterial block (TTToonInput.hlsl), same in every pass.
// The outline pass needs smooth vertex normals; leave _OutlineWidth at 0 (and the pass is disabled by the kit builder) on hard-edged meshes.
Shader "TerribleTransit/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base colour", Color) = (1,1,1,1)
        _ShadeColor ("Shade colour", Color) = (0.62,0.58,0.78,1)
        _DeepShadeColor ("Deep shade colour", Color) = (0.36,0.32,0.55,1)
        _Threshold ("Band 1 edge", Range(0,1)) = 0.5
        _Threshold2 ("Band 2 edge", Range(0,1)) = 0.12
        _Softness ("Band edge softness", Range(0.001,0.3)) = 0.02
        _SpecColor ("Highlight colour", Color) = (1,1,1,1)
        _SpecSize ("Highlight size", Range(0,1)) = 0.0
        _RimColor ("Rim colour", Color) = (1,0.95,0.85,1)
        _RimPower ("Rim power", Range(0.5,8)) = 3
        _RimAmount ("Rim amount", Range(0,1)) = 0.25
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
        _AmbientMix ("Ambient mix", Range(0,1)) = 0.6
        _ReceiveShadows ("Receive shadows", Range(0,1)) = 1
        _OutlineColor ("Outline colour", Color) = (0.1,0.07,0.12,1)
        _OutlineWidth ("Outline width", Range(0,8)) = 0
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.5
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha clip", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "UniversalMaterialType" = "SimpleLit" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ToonVert
            #pragma fragment ToonFrag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "TTToonInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ToonVert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // three tones: lit, shade, deep shade
            half3 Bands(half t)
            {
                half b1 = smoothstep(_Threshold - _Softness, _Threshold + _Softness, t);
                half b2 = smoothstep(_Threshold2 - _Softness, _Threshold2 + _Softness, t);
                half3 tone = lerp(_DeepShadeColor.rgb, _ShadeColor.rgb, b2);
                return lerp(tone, half3(1, 1, 1), b1);
            }

            half3 LightTerm(Light l, float3 n, float3 v, half3 albedo, out half lit)
            {
                half shadow = lerp(1.0h, l.shadowAttenuation, _ReceiveShadows);
                half ndl = saturate(dot(n, l.direction));
                half t = ndl * shadow * l.distanceAttenuation;
                lit = t;
                half3 c = albedo * l.color * Bands(t);
                if (_SpecSize > 0.001h)
                {
                    half nh = saturate(dot(n, normalize(l.direction + v)));
                    half s = smoothstep(1.0h - _SpecSize - _Softness, 1.0h - _SpecSize + _Softness, nh) * step(0.5h, t);
                    c += _SpecColor.rgb * l.color * s;
                }
                return c;
            }

            half4 ToonFrag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                clip(tex.a - _Cutoff);
                #endif
                half3 albedo = tex.rgb;
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half4 shadowMask = half4(1, 1, 1, 1);
                half lit;
                InputData inputData = (InputData)0;     // the cluster light loop reads position and screen uv from this
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, shadowMask);
                half3 col = LightTerm(mainLight, n, v, albedo, lit);
                half mainLit = lit;

                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint d = 0; d < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); d++)
                {
                    Light extra = GetAdditionalLight(d, i.positionWS, shadowMask);
                    col += LightTerm(extra, n, v, albedo, lit);
                }
                #endif
                LIGHT_LOOP_BEGIN(count)
                    Light extra = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                    col += LightTerm(extra, n, v, albedo, lit);
                LIGHT_LOOP_END
                #endif

                // ambient fills the shade so it never goes black; the deep band is a colour, not a hole
                col += albedo * SampleSH(n) * _AmbientMix * 0.5h;

                half rim = pow(1.0h - saturate(dot(n, v)), _RimPower);
                col += _RimColor.rgb * smoothstep(0.55h - _Softness, 0.55h + _Softness, rim) * _RimAmount * saturate(mainLit + 0.25h);

                col += _EmissionColor.rgb;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // Inverted hull outline: off while _OutlineWidth is 0 (the kit builder also disables the pass on those materials).
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "TTToonInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half fogFactor : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings OutlineVert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float4 cs = TransformObjectToHClip(input.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(input.normalOS);
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float2 dir = nCS / max(length(nCS), 1e-4);
                float aspect = _ScreenParams.x / _ScreenParams.y;
                cs.xy += dir * float2(1.0 / aspect, 1.0) * (_OutlineWidth * 0.004) * cs.w;
                if (_OutlineWidth <= 0.0001) cs = float4(0, 0, 0, 0); // degenerate: nothing is drawn
                o.positionCS = cs;
                o.fogFactor = ComputeFogFactor(cs.z);
                return o;
            }

            half4 OutlineFrag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                return half4(MixFog(_OutlineColor.rgb, i.fogFactor), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "TTToonInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            #include "TTToonInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #include "TTToonInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
