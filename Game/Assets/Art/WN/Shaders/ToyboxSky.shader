// Gradient sky with a soft sun and painted clouds. ToyboxWeather sets every property.
Shader "TerribleTransit/ToyboxSky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.32, 0.55, 0.86, 1)
        _Horizon ("Horizon", Color) = (0.77, 0.87, 0.94, 1)
        _Ground ("Below the horizon", Color) = (0.55, 0.56, 0.55, 1)
        _CloudColour ("Clouds", Color) = (1, 0.98, 0.95, 1)
        _Clouds ("Cloud cover", Range(0, 1)) = 0.3
        _SunColour ("Sun", Color) = (1, 0.92, 0.75, 1)
        _SunDirection ("Direction to the sun", Vector) = (0.4, 0.7, -0.5, 0)
        _SunDisc ("Sun strength", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ToyboxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _Ground, _CloudColour, _SunColour;
                float4 _SunDirection;
                float _Clouds, _SunDisc;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.direction = positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                half3 sky = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(d.y), 0.55));
                sky = lerp(sky, _Ground.rgb, saturate(-d.y * 8.0));
                float sun = saturate(dot(d, normalize(_SunDirection.xyz)));
                sky += _SunColour.rgb * (pow(sun, 900.0) * 1.6 + pow(sun, 12.0) * 0.18) * _SunDisc;
                if (d.y > 0.02)
                {
                    float2 uv = d.xz / (d.y + 0.12) * 1.3 + _Time.y * 0.003;
                    float n = TT_Noise(uv) * 0.55 + TT_Noise(uv * 2.3) * 0.3 + TT_Noise(uv * 5.1) * 0.15;
                    float cover = smoothstep(1.0 - _Clouds, 1.25 - _Clouds, n + _Clouds * 0.25);
                    half3 cloud = _CloudColour.rgb * (0.88 + 0.12 * TT_Noise(uv * 3.0 + 4.0));
                    sky = lerp(sky, cloud, cover * saturate(d.y * 6.0));
                }
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
