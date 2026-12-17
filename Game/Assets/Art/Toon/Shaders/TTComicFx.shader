// G08/G02 comic FX particle shader. CANDIDATE awaiting owner approval. No textures: every shape is drawn from a distance function,
// so the VFX library needs no art files. Inked edge (comic outline), soft or hard. Unlit, no depth-texture read, so cheap on min-spec.
// Shape: 0 disc, 1 spiked (star / POW burst), 2 ring, 3 streak, 4 square, 5 exclaim, 6 drop, 7 heart, 8 bolt, 9 note.
// SRP batcher compatible (all material data in UnityPerMaterial); particle vertex colour tints and fades.
Shader "TerribleTransit/ComicFx"
{
    Properties
    {
        [HDR] _Color ("Tint", Color) = (1,1,1,1)
        _InkColor ("Ink colour", Color) = (0.08,0.05,0.1,1)
        _InkWidth ("Ink width", Range(0,0.2)) = 0.04
        _Softness ("Edge softness", Range(0.002,0.5)) = 0.02
        [IntRange] _Shape ("Shape", Range(0,9)) = 0
        _Points ("Spike count", Range(3,16)) = 8
        _Inner ("Spike inner radius", Range(0.05,0.45)) = 0.25
        _Thin ("Streak thickness", Range(0.02,0.5)) = 0.12
        [Toggle] _StreakAlongY ("Streak runs along uv.y (stretched billboards)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "ComicFx"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _InkColor;
                half _InkWidth;
                half _Softness;
                half _Shape;
                half _Points;
                half _Inner;
                half _Thin;
                half _StreakAlongY;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }

            float SdSegment(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a, ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h);
            }

            // positive inside the shape, in uv units (the quad spans -0.5..0.5)
            float Shape(float2 p)
            {
                float r = length(p);
                int s = (int)(_Shape + 0.5);
                if (s == 1)
                {
                    float a = atan2(p.y, p.x);
                    float k = pow(abs(cos(a * _Points * 0.5)), 1.5);
                    return lerp(_Inner, 0.48, k) - r;
                }
                if (s == 2) { float w = max(_Thin * 0.5, 0.02); return w - abs(r - (0.48 - w)); }
                if (s == 3)
                {
                    float2 q = _StreakAlongY > 0.5 ? p.yx : p;   // a stretched billboard lengthens the quad along uv.y (to be confirmed in the editor)
                    float x = saturate(1.0 - abs(q.x) * 2.0);
                    return _Thin * 0.5 * pow(x, 0.7) - abs(q.y);
                }
                if (s == 4) return 0.46 - max(abs(p.x), abs(p.y));
                if (s == 5)
                {
                    float bar = 0.075 - SdSegment(p, float2(0, -0.12), float2(0, 0.38));
                    float dot_ = 0.085 - length(p - float2(0, -0.36));
                    return max(bar, dot_);
                }
                if (s == 6)
                {
                    float y = p.y + 0.42;                                  // 0 at the bottom, 0.84 at the tip
                    float w = 0.3 * sqrt(saturate(1.0 - y / 0.84)) * smoothstep(0.0, 0.18, y);
                    float body = 0.28 - length(p - float2(0, -0.14));
                    return max(body, w - abs(p.x));
                }
                if (s == 7)
                {
                    float2 q = float2(p.x, p.y + 0.04) * 2.7;
                    float f = pow(q.x * q.x + q.y * q.y - 1.0, 3.0) - q.x * q.x * q.y * q.y * q.y;
                    return -f * 0.09;
                }
                if (s == 8)
                {
                    float w = 0.07;
                    float d = min(SdSegment(p, float2(0.12, 0.45), float2(-0.1, 0.02)),
                              min(SdSegment(p, float2(-0.1, 0.02), float2(0.1, -0.04)),
                                  SdSegment(p, float2(0.1, -0.04), float2(-0.12, -0.45))));
                    return w - d;
                }
                if (s == 9)
                {
                    float head = 0.15 - length((p - float2(-0.13, -0.3)) * float2(1.0, 1.25));
                    float stem = 0.045 - SdSegment(p, float2(0.02, -0.3), float2(0.02, 0.36));
                    float flag = 0.05 - SdSegment(p, float2(0.02, 0.36), float2(0.26, 0.14));
                    return max(head, max(stem, flag));
                }
                return 0.48 - r;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float d = Shape(i.uv - 0.5);
                half outer = saturate(d / _Softness);
                if (outer <= 0.001h) discard;                    // outside the shape: no overdraw cost beyond the quad
                half fill = saturate((d - _InkWidth) / _Softness);
                half4 tint = _Color * i.color;
                half3 rgb = lerp(_InkColor.rgb * tint.a, tint.rgb, fill);
                half a = outer * tint.a;
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
