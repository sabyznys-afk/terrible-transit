// Flat road wear and small plants, coloured by vertex and lit by the sun and the sky.
// uv in -1..1 over a decal; uv2.x: 0 solid, 1 ragged stain, 2 tyre stripe, 3 picture (uv2.y: atlas cell 0..3).
Shader "TerribleTransit/FxGround"
{
    Properties { [Toggle] _ZWrite ("Write depth", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_ZWrite] Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float _TT_Wetness;
            TEXTURE2D(_DecalAtlas); SAMPLER(sampler_DecalAtlas);

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 shape : TEXCOORD1; half4 colour : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 shape : TEXCOORD1; half4 colour : COLOR; float3 positionWS : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.shape = input.shape;
                o.colour = input.colour;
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
                half4 c = i.colour;
                if (i.shape.x > 2.5)
                {
                    float cell = floor(i.shape.y + 0.5);
                    // cell 0 is the top left of the picture; texture v runs upwards
                    float2 corner = float2(fmod(cell, 2.0), 1.0 - floor(cell / 2.0));
                    half4 picture = SAMPLE_TEXTURE2D(_DecalAtlas, sampler_DecalAtlas, (corner + saturate(i.uv * 0.5 + 0.5)) * 0.5);
                    c *= picture;
                }
                else if (i.shape.x > 1.5)
                {
                    float end = i.uv.y * i.uv.y;
                    c.a *= saturate(1.0 - i.uv.x * i.uv.x) * saturate(1.0 - end * end) * (0.4 + 0.9 * Noise(i.positionWS.xz * 11.0));
                }
                else if (i.shape.x > 0.5)
                    c.a *= saturate((1.0 - length(i.uv) + (Noise(i.positionWS.xz * 9.0) - 0.5) * 0.9) * 2.0);
                Light sun = GetMainLight();
                c.rgb *= SampleSH(float3(0, 1, 0)) + sun.color * saturate(sun.direction.y);
                c.rgb *= 1.0 - 0.35 * _TT_Wetness;
                c.a *= saturate((150.0 - distance(_WorldSpaceCameraPos, i.positionWS)) / 50.0);
                return c;
            }
            ENDHLSL
        }
    }
}
