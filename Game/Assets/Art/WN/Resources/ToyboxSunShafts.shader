// Screen-space sun shafts, drawn by ToyboxSunShafts (Runtime). It lives in Resources so a player build keeps it.
//   0 Mask:      low resolution; the sky around the sun, minus buildings (depth) and clouds (same deck as the sky).
//   1 Blur:      radial blur toward the sun, run twice with a long and then a short step.
//   2 Composite: added onto the camera colour.
// Texture UVs are carried one to one from pass to pass; _TT_ShaftFlip says whether v = 0 is the top of the picture.
Shader "Hidden/TerribleTransit/SunShafts"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"
        #include "../Shaders/ToyboxCommon.hlsl"

        TEXTURE2D_X_FLOAT(_TT_ShaftDepth);
        TEXTURE2D_X(_TT_ShaftSource);

        float _TT_ShaftFlip;

        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

        Varyings Vert(uint id : SV_VertexID)
        {
            Varyings o;
            o.positionCS = GetFullScreenTriangleVertexPosition(id);
            o.uv = GetFullScreenTriangleTexCoord(id);
            return o;
        }

        float RawDepth(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_TT_ShaftDepth, sampler_PointClamp, uv, 0).r; }

        bool IsSky(float depth)
        {
        #if UNITY_REVERSED_Z
            return depth <= 1e-7;
        #else
            return depth >= 0.9999999;
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "ShaftMask"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            float4 _TT_ShaftSun;        // xyz: direction to the sun
            float4 _TT_ShaftRight, _TT_ShaftUp, _TT_ShaftForward;
            float4 _TT_ShaftProjection; // xy: 1 / projection scale, zw: off-centre shift
            float4 _TT_ShaftParams;     // x: cloud cover, y: how much clouds block, z: how much far haze lets through
            float4 _TT_ShaftTexel;      // xy: one full-resolution depth texel

            float Open(float2 uv, float cloud)
            {
                float depth = RawDepth(uv);
                if (IsSky(depth)) return 1.0 - cloud;
                // far buildings stand in the haze and hide less of the light
                return _TT_ShaftParams.z * saturate((LinearEyeDepth(depth, _ZBufferParams) - 40.0) / 400.0);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 screen = float2(i.uv.x, lerp(i.uv.y, 1.0 - i.uv.y, _TT_ShaftFlip));
                float2 view = (screen * 2.0 - 1.0) * _TT_ShaftProjection.xy + _TT_ShaftProjection.zw;
                float3 d = normalize(_TT_ShaftForward.xyz + _TT_ShaftRight.xyz * view.x + _TT_ShaftUp.xyz * view.y);
                float toward = saturate(dot(d, _TT_ShaftSun.xyz));
                float t4 = toward * toward; t4 *= t4;
                float t8 = t4 * t4;
                float t16 = t8 * t8;
                float glare = t16 * t16 * t16 * 0.75 + t8 * 0.25;
                if (glare < 0.002) return 0;

                float cloud = 0.0;
                if (d.y > 0.0)
                    cloud = TT_CloudCover(TT_CloudNoise(TT_CloudUV(d)), _TT_ShaftParams.x) * saturate(d.y * 7.0) * _TT_ShaftParams.y;
                // four taps: thin edges count by how much of the low-resolution pixel they cover, so they do not crawl
                float2 o = _TT_ShaftTexel.xy;
                float open = Open(i.uv + float2(-o.x, -o.y), cloud) + Open(i.uv + float2(o.x, -o.y), cloud)
                           + Open(i.uv + float2(-o.x, o.y), cloud) + Open(i.uv + float2(o.x, o.y), cloud);
                return open * 0.25 * glare;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShaftBlur"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #define TT_SHAFT_SAMPLES 12
            float4 _TT_ShaftBlur;       // xy: sun in screen space (v = 0 at the bottom), z: this pass's share of the reach, w: aspect

            half4 Frag(Varyings i) : SV_Target
            {
                float2 sun = float2(_TT_ShaftBlur.x, lerp(_TT_ShaftBlur.y, 1.0 - _TT_ShaftBlur.y, _TT_ShaftFlip));
                float2 toSun = sun - i.uv;
                float distance = length(toSun * float2(_TT_ShaftBlur.w, 1.0));
                // march toward the sun, but never farther than a set length on screen
                float2 step = toSun * (min(1.0, 0.9 / max(distance, 1e-4)) * _TT_ShaftBlur.z / TT_SHAFT_SAMPLES);
                float sum = 0.0, weights = 0.0;
                for (int s = 0; s < TT_SHAFT_SAMPLES; s++)
                {
                    float weight = 1.0 - 0.6 * s / TT_SHAFT_SAMPLES;
                    sum += SAMPLE_TEXTURE2D_X_LOD(_TT_ShaftSource, sampler_LinearClamp, i.uv + step * s, 0).r * weight;
                    weights += weight;
                }
                return sum / weights;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShaftComposite"
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            float4 _TT_ShaftColour;     // rgb: sun colour times strength
            float _TT_ShaftDepthFlip;   // 1 when the depth and mask textures are upside down relative to the target

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = float2(i.uv.x, lerp(i.uv.y, 1.0 - i.uv.y, _TT_ShaftDepthFlip));
                float light = SAMPLE_TEXTURE2D_X_LOD(_TT_ShaftSource, sampler_LinearClamp, uv, 0).r;
                // the sky near the sun is bright already: shafts show mainly over what stands in front of it
                float sky = IsSky(RawDepth(uv)) ? 0.55 : 1.0;
                return half4(_TT_ShaftColour.rgb * (light * sky), 0);
            }
            ENDHLSL
        }
    }
}
