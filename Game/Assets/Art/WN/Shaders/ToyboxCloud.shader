// Sky clouds: unlit-looking, shaded only by the sun's direction, and NOT fogged (they sit above the haze the weather paints on the city).
Shader "TerribleTransit/ToyboxCloud"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (1, 0.97, 0.93, 1)
        _Shade ("Shade strength", Range(0, 1)) = 0.42
        _Fade ("Opacity", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Shade;
                half _Fade;
            CBUFFER_END
            float4 _TT_SunDir;     // set by ToyboxWeather: toward the sun
            float4 _TT_SunGlow;    // sun colour, linear

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 toSun = normalize(_TT_SunDir.xyz + float3(0, 1e-4, 0));
                float lit = saturate(dot(n, toSun) * 0.5 + 0.5);              // wrapped light: shadow sides stay soft
                float under = saturate(-n.y);                                  // flat bellies are the darkest
                half3 colour = _BaseColor.rgb * (1.0 - _Shade * (1.0 - lit * lit) - 0.25 * _Shade * under);
                colour += _TT_SunGlow.rgb * 0.12 * saturate(dot(n, toSun));    // a warm rim where the sun hits
                float far = length(i.positionWS - _WorldSpaceCameraPos);
                float edge = saturate((3600.0 - far) / 900.0);                 // fade out at the rim of the cloud ring
                return half4(colour, _Fade * edge);
            }
            ENDHLSL
        }
    }
}
