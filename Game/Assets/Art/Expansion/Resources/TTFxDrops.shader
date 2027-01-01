// Drops on the cab side of the windscreen, cleared by two wipers. Drawn with the glass pane's own mesh. Loaded from
// Resources, so a player build includes it.
Shader "TerribleTransit/FxDrops"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4x4 _WorldToBus;
                float4 _BusForward;
                float4 _Pivots;     // bus-local x,y of the two wiper pivots
                float4 _Sweep;      // x: parked angle, y: far angle (radians), z,w: inner and outer radius of the blade (m)
                float _Phase, _Period, _Idle, _Fill, _Amount;
            CBUFFER_END
            float _TT_Night;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // seconds since a blade last passed this point; the blade is at 0.5 - 0.5 cos(2 pi phase) of its sweep
            float Since(float2 p, float2 pivot)
            {
                float2 d = p - pivot;
                float r = length(d);
                if (r < _Sweep.z || r > _Sweep.w) return 1000.0;
                float angle = atan2(d.y, d.x);
                if (angle > _Sweep.x || angle < _Sweep.y) return 1000.0;
                float a = saturate((_Sweep.x - angle) / (_Sweep.x - _Sweep.y));
                float hit = acos(clamp(1.0 - 2.0 * a, -1.0, 1.0)) / 6.2831853;
                float f = frac(_Phase);
                return min(frac(f - hit), frac(f - (1.0 - hit))) * _Period + _Idle;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (dot(normalize(i.normalWS), _BusForward.xyz) > -0.1) discard;     // the cab side only
                float2 p = mul(_WorldToBus, float4(i.positionWS, 1.0)).xy;
                const float size = 0.032;
                float2 cell = floor(p / size);
                if (Hash(cell) < 0.45) discard;
                float2 centre = (cell + 0.5 + (float2(Hash(cell + 3.1), Hash(cell + 7.7)) - 0.5) * 0.4) * size;
                float2 d = (p - centre) / (size * (0.14 + 0.16 * Hash(cell + 11.3)));
                float r = length(d);
                if (r > 1.0) discard;
                float since = min(Since(centre, _Pivots.xy), Since(centre, _Pivots.zw));
                float shown = saturate((since - _Fill * Hash(cell + 5.9)) * 4.0);
                float rim = smoothstep(0.45, 1.0, r);
                float glint = saturate(1.0 - length(d - float2(-0.35, 0.4)) * 3.0);
                half3 colour = lerp(half3(0.78, 0.86, 0.94), half3(0.25, 0.3, 0.36), rim * 0.7) + glint * 0.5;
                colour *= 1.0 - 0.6 * _TT_Night;
                float alpha = (0.22 + 0.28 * rim + 0.4 * glint) * shown * _Amount * saturate((1.0 - r) * 5.0);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
