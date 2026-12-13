// Gradient sky with a soft sun or moon, stars and painted clouds; its horizon is the colour of the far haze.
// ToyboxWeather sets every property and the _TT_Air globals.
Shader "TerribleTransit/ToyboxSky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.32, 0.55, 0.86, 1)
        _Horizon ("Horizon", Color) = (0.77, 0.87, 0.94, 1)
        _Ground ("Haze at and below the horizon", Color) = (0.72, 0.83, 0.93, 1)
        _CloudColour ("Clouds", Color) = (1, 0.98, 0.95, 1)
        _Clouds ("Cloud cover", Range(0, 1)) = 0.3
        _SunColour ("Sun", Color) = (1, 0.92, 0.75, 1)
        _SunDirection ("Direction to the sun", Vector) = (0.4, 0.7, -0.5, 0)
        _SunDisc ("Sun strength", Range(0, 1)) = 1
        _Night ("Night (moon and stars)", Range(0, 1)) = 0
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
                float _Clouds, _SunDisc, _Night;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.direction = positionOS.xyz;
                return o;
            }

            float CloudNoise(float2 uv)
            {
                return TT_Noise(uv) * 0.52 + TT_Noise(uv * 2.3 + 5.1) * 0.27 + TT_Noise(uv * 5.1 + 11.7) * 0.14 + TT_Noise(uv * 11.3 + 2.9) * 0.07;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float3 toSun = normalize(_SunDirection.xyz);
                float up = saturate(d.y);
                half3 sky = lerp(_Horizon.rgb, _Zenith.rgb, pow(up, 0.55));
                float sun = saturate(dot(d, toSun));
                sky += _SunColour.rgb * (pow(sun, 900.0) * 1.6 + pow(sun, 12.0) * 0.18) * _SunDisc * (1.0 - _Night);

                if (_Night > 0.0 && d.y > 0.0)
                {
                    float3 p = d * 190.0, cell = floor(p);
                    float h = TT_Hash(cell.xy + cell.z * 37.71);
                    float star = step(0.985, h) * saturate(1.0 - length(frac(p) - 0.5) * 2.6);
                    sky += star * (0.4 + 0.9 * frac(h * 97.0)) * saturate(d.y * 5.0) * _Night;
                    float moon = smoothstep(0.99982, 0.99988, sun);
                    float craters = 0.82 + 0.18 * TT_Noise(d.xy * 260.0);
                    sky = lerp(sky, _SunColour.rgb * craters * 1.25, moon * _Night);
                    sky += _SunColour.rgb * pow(sun, 260.0) * 0.16 * _Night;
                }

                if (d.y > 0.0)
                {
                    float2 uv = d.xz / (d.y + 0.14) * 1.25 + _Time.y * float2(0.0035, 0.0012);
                    // thin high wisps
                    float wisp = CloudNoise(uv * float2(0.55, 2.4) + 40.0);
                    sky = lerp(sky, _CloudColour.rgb, smoothstep(0.56, 0.86, wisp) * 0.3 * saturate(d.y * 5.0) * (0.3 + _Clouds));
                    // heaped clouds, brighter on the side that faces the sun
                    float n = CloudNoise(uv);
                    float cover = smoothstep(1.0 - _Clouds, 1.24 - _Clouds, n + _Clouds * 0.25);
                    float lit = saturate(0.6 + (n - CloudNoise(uv + toSun.xz * 0.16)) * 3.5);
                    half3 cloud = _CloudColour.rgb * (0.78 + 0.24 * lit) + _SunColour.rgb * pow(sun, 6.0) * 0.12 * _SunDisc * (1.0 - cover);
                    sky = lerp(sky, cloud, cover * saturate(d.y * 7.0));
                }

                // the far haze sits on the horizon, so distant ridges melt into the sky instead of meeting a band
                float haze = exp(-up * 11.0);
                sky = lerp(sky, _Ground.rgb, haze * 0.94);
                sky += TT_SunScatter(d) * haze;
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
