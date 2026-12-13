// One lit shader for every opaque Toybox surface. The surface family comes per vertex in TEXCOORD1.x
// (ASSET_PIPELINE_RECIPES/benchmarks/common/surfaces.py); family 0 is the default for meshes without it.
// Property names match URP Lit so property blocks and the importers keep working.
Shader "TerribleTransit/Toybox"
{
    Properties
    {
        _BaseMap ("Palette", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _EmissionMap ("Emission map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
        _Smoothness ("Smoothness offset", Range(-0.5, 0.5)) = 0
        _Family ("Family when the mesh has none", Float) = 0
        _Rim ("Toy rim light", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            float _Smoothness, _Family, _Rim;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ToyboxCommon.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 surface : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                nointerpolation float family : TEXCOORD4;
                float fog : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.positionOS = input.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.family = input.surface.x > 0.5 ? round(input.surface.x) : _Family;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            struct Surf
            {
                half3 albedo;
                half smoothness, metallic, porosity, wrap;
                float3 normal;
            };

            // family numbers: see surfaces.py
            Surf Surface(int family, half3 colour, float3 positionWS, float3 positionOS, float3 n)
            {
                Surf s;
                s.albedo = colour; s.smoothness = 0.22; s.metallic = 0; s.porosity = 0.35; s.wrap = 0; s.normal = n;
                float grain = TT_FilteredNoise3(positionOS * 23.0);
                if (family == 1)
                {
                    float coat = TT_FilteredNoise3(positionOS * 1.4);
                    s.smoothness = 0.66 + 0.06 * (coat - 0.5);
                    s.porosity = 0.08;
                    s.albedo *= 0.985 + 0.03 * coat;
                }
                else if (family == 2)
                {
                    s.smoothness = 0.14 + 0.04 * (TT_FilteredNoise3(positionWS * 3.1) - 0.5);
                    s.porosity = 0.7;
                    float mottle = TT_FilteredNoise3(positionWS * 2.2);
                    s.albedo *= 0.95 + 0.1 * mottle;
                    s.normal = TT_Bump(positionWS, n, TT_FilteredNoise3(positionWS * 14.0), 0.0035);
                }
                else if (family == 3) { s.smoothness = 0.44; s.porosity = 0.1; }
                else if (family == 4) { s.smoothness = 0.12; s.porosity = 0.15; s.albedo *= 0.96 + 0.08 * grain; }
                else if (family == 5) { s.smoothness = 0.78; s.metallic = 0.85; s.porosity = 0.0; }
                else if (family == 6)
                {
                    s.smoothness = 0.05; s.porosity = 0.9; s.wrap = 0.12;
                    s.albedo *= 0.93 + 0.14 * TT_FilteredNoise3(positionOS * 70.0);
                }
                else if (family == 7)
                {
                    float rings = TT_FilteredNoise(float2((positionOS.x + positionOS.z) * 34.0, positionOS.y * 3.0));
                    s.albedo *= 0.84 + 0.3 * rings; s.smoothness = 0.3; s.porosity = 0.6;
                }
                else if (family == 8 || family == 9)
                {
                    bool brick = family == 8;
                    float2 c = TT_Courses(TT_Planar(positionWS, n), brick ? float2(0.34, 0.125) : float2(0.72, 0.36), brick ? 0.008 : 0.01);
                    half3 mortar = colour * 0.55 + half3(0.28, 0.26, 0.23);
                    s.albedo = lerp(mortar, colour * (0.86 + 0.28 * c.y), c.x);
                    s.smoothness = brick ? 0.1 : 0.16;
                    s.porosity = lerp(0.95, 0.72, c.x);
                    s.normal = TT_Bump(positionWS, n, c.x, brick ? 0.007 : 0.005);
                }
                else if (family == 10)
                {
                    s.smoothness = 0.12; s.porosity = 0.8;
                    s.albedo *= 0.92 + 0.1 * TT_FilteredNoise(positionWS.xz * 22.0) + 0.06 * TT_FilteredNoise(positionWS.xz * 1.1);
                    if (n.y > 0.9)
                    {
                        float2 slab = TT_Courses(positionWS.xz, float2(0.9, 0.6), 0.006);
                        s.albedo *= lerp(0.72, 0.94 + 0.12 * slab.y, slab.x);
                        s.normal = TT_Bump(positionWS, n, slab.x, 0.005);
                    }
                }
                else if (family == 11)
                {
                    s.smoothness = 0.14; s.porosity = 0.9;
                    float speck = TT_FilteredNoise(positionWS.xz * 36.0);
                    s.albedo *= 0.88 + 0.18 * speck + 0.1 * TT_FilteredNoise(positionWS.xz * 0.7);
                    if (n.y > 0.9) s.normal = TT_Bump(positionWS, n, speck, 0.0025);
                }
                else if (family == 12)
                {
                    s.smoothness = 0.18; s.porosity = 0.25; s.wrap = 0.35;
                    s.albedo *= 0.84 + 0.32 * TT_FilteredNoise3(positionWS * 3.8);
                }
                else if (family == 13) { s.smoothness = 0.28; s.porosity = 0.05; s.wrap = 0.22; }
                else if (family == 14) { s.smoothness = 0.38; s.porosity = 0.2; s.albedo *= 0.9 + 0.2 * TT_FilteredNoise(float2((positionOS.x + positionOS.z) * 55.0, positionOS.y * 8.0)); }
                else if (family == 15) { s.smoothness = 0.5; s.porosity = 0.0; }
                return s;
            }

            // expanding rings where drops land
            float3 Ripples(float3 positionWS, float3 n)
            {
                float2 grid = positionWS.xz * 2.8, cell = floor(grid), local = frac(grid) - 0.5;
                float phase = frac(_Time.y * 1.4 + TT_Hash(cell));
                float2 centre = (float2(TT_Hash(cell + 3.1), TT_Hash(cell + 7.7)) - 0.5) * 0.4;
                float2 d = local - centre;
                float r = length(d), ring = sin(saturate(1.0 - abs(r - phase * 0.45) * 14.0) * 3.14159) * (1.0 - phase);
                float2 slope = d / max(r, 1e-3) * ring * 0.42 * _TT_Rain;
                return normalize(n + float3(slope.x, 0, slope.y));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                int family = (int)round(i.family);
                float3 n = normalize(i.normalWS);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                Surf s = Surface(family, base.rgb, i.positionWS, i.positionOS, n);
                s.smoothness = saturate(s.smoothness + _Smoothness);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float dist = length(_WorldSpaceCameraPos - i.positionWS);

                float wet = _TT_Wetness;
                if (wet > 0.001 && !TT_Sheltered(i.positionWS))
                {
                    float upward = saturate(n.y);
                    float streak = TT_FilteredNoise(float2(i.positionWS.x + i.positionWS.z, i.positionWS.y * 0.4) * 1.5);
                    float w = wet * lerp(0.58 + 0.16 * streak, 1.0, upward);
                    s.albedo *= 1.0 - w * s.porosity * 0.50;
                    s.albedo *= lerp(half3(1, 1, 1), half3(0.92, 0.96, 1.03), w * s.porosity * 0.55);
                    s.smoothness = lerp(s.smoothness, lerp(0.72, 0.86, upward), w * 0.88);
                    if (n.y > 0.94 && (family == 9 || family == 10 || family == 11))
                    {
                        float pool = TT_Noise(i.positionWS.xz * 0.28) * 0.72 + TT_Noise(i.positionWS.xz * 1.05) * 0.28;
                        float threshold = 1.0 - _TT_Puddles * 0.62;
                        float dampRim = smoothstep(threshold - 0.08, threshold + 0.01, pool) * wet;
                        float m = smoothstep(threshold, threshold + 0.045, pool) * wet;
                        s.albedo *= 1.0 - 0.16 * dampRim - 0.24 * m;
                        s.smoothness = lerp(s.smoothness, 0.90, dampRim * 0.5);
                        s.smoothness = lerp(s.smoothness, 0.975, m);
                        s.normal = normalize(lerp(s.normal, n, m));
                        float rippleKeep = saturate(1.0 - dist / 40.0);
                        if (m > 0.01 && _TT_Rain > 0.01 && rippleKeep > 0.01)
                            s.normal = normalize(lerp(s.normal, Ripples(i.positionWS, s.normal), m * rippleKeep));
                    }
                }

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = s.normal;
                input.viewDirectionWS = viewDir;
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.fogCoord = i.fog;
                input.bakedGI = SampleSH(s.normal);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);

                SurfaceData data = (SurfaceData)0;
                data.albedo = s.albedo;
                data.metallic = s.metallic;
                data.smoothness = s.smoothness;
                data.normalTS = half3(0, 0, 1);
                data.occlusion = 1;
                data.alpha = 1;
                data.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;

                // a soft sky-coloured edge light separates rounded shapes from what is behind them
                float fresnel = pow(1.0 - saturate(dot(s.normal, input.viewDirectionWS)), 4.0);
                data.emission += fresnel * _Rim * (0.25 + s.smoothness) * SampleSH(float3(0, 1, 0)) * s.albedo;
                if (s.wrap > 0)
                {
                    Light sun = GetMainLight(input.shadowCoord);
                    float ndl = dot(s.normal, sun.direction);
                    float extra = saturate((ndl + s.wrap) / (1.0 + s.wrap)) - saturate(ndl);
                    data.emission += s.albedo * sun.color * extra * lerp(0.6, 1.0, sun.shadowAttenuation);
                }

                half4 colour = UniversalFragmentPBR(input, data);
                colour.rgb = MixFog(colour.rgb, input.fogCoord);
                return half4(colour.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection, _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 direction = normalize(_LightPosition - positionWS);
            #else
                float3 direction = _LightDirection;
            #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, direction)));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }
            half Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
