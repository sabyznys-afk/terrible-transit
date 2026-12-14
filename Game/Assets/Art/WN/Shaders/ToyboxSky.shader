// Gradient sky with a soft sun or moon, a star field with a Milky Way and painted clouds; its horizon is the colour
// of the far haze. ToyboxWeather sets every property and the _TT_Air globals.
// Stars are placed by a hash of the view direction (cube faces, equal-angle cells) and drawn as round spots a few
// pixels wide, so they neither form a grid nor flicker as single pixels.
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
        _Night ("Night (moon and night colours)", Range(0, 1)) = 0
        _Stars ("Star visibility", Range(0, 1)) = 0
        _MilkyWay ("Milky Way strength", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ToyboxCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith, _Horizon, _Ground, _CloudColour, _SunColour;
                float4 _SunDirection;
                float _Clouds, _SunDisc, _Night, _Stars, _MilkyWay;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.direction = positionOS.xyz;
                return o;
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float Noise3D(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(Hash33(i).x, Hash33(i + float3(1, 0, 0)).x, f.x);
                float b = lerp(Hash33(i + float3(0, 1, 0)).x, Hash33(i + float3(1, 1, 0)).x, f.x);
                float c = lerp(Hash33(i + float3(0, 0, 1)).x, Hash33(i + float3(1, 0, 1)).x, f.x);
                float e = lerp(Hash33(i + float3(0, 1, 1)).x, Hash33(i + float3(1, 1, 1)).x, f.x);
                return lerp(lerp(a, b, f.y), lerp(c, e, f.y), f.z);
            }

            // blue-white, white, warm and now and then orange
            float3 StarColour(float t)
            {
                if (t < 0.34) return float3(0.55, 0.70, 1.0);
                if (t < 0.72) return float3(0.95, 0.96, 1.0);
                if (t < 0.93) return float3(1.0, 0.82, 0.55);
                return float3(1.0, 0.56, 0.34);
            }

            // One layer: at most one star per cell of a cube face. cells: per face edge; pixel: angle of one pixel;
            // radius: spot radius in pixels. The spot stays inside its cell (margin), so no neighbour search is needed.
            float3 StarLayer(float3 d, float cells, float density, float radius, float dim, float bright, float twinkle, float halo, float pixel)
            {
                float3 a = abs(d);
                float face; float2 uv; float major;
                if (a.x >= a.y && a.x >= a.z) { face = d.x > 0.0 ? 0.0 : 1.0; uv = d.zy; major = a.x; }
                else if (a.y >= a.z) { face = d.y > 0.0 ? 2.0 : 3.0; uv = d.xz; major = a.y; }
                else { face = d.z > 0.0 ? 4.0 : 5.0; uv = d.xy; major = a.z; }
                float2 grid = (atan(uv / major) * (4.0 / PI) * 0.5 + 0.5) * cells;
                float2 cell = floor(grid);
                float3 h = Hash33(float3(cell, face * 31.0 + cells));
                if (h.x >= density) return 0;

                float3 h2 = Hash33(float3(cell.yx + 19.19, face * 17.0 + cells * 3.0));
                float2 spot = (cell + 0.2 + 0.6 * h.yz) / cells * 2.0 - 1.0;
                float2 t = tan(spot * (PI / 4.0));
                float3 star;
                if (face < 1.5) star = float3(face < 0.5 ? 1.0 : -1.0, t.y, t.x);
                else if (face < 3.5) star = float3(t.x, face < 2.5 ? 1.0 : -1.0, t.y);
                else star = float3(t.x, t.y, face < 4.5 ? 1.0 : -1.0);
                float distance = length(d - normalize(star));

                // most stars are dim, a few stand out
                float magnitude = lerp(dim, bright, h2.x * h2.x * h2.x);
                float r = pixel * radius * (0.85 + 0.4 * h2.x);
                float light = exp(-(distance * distance) / (r * r));
                if (halo > 0.0) light += halo * exp(-distance / (pixel * 3.5));
                // slow and slight; stronger near the horizon, where the air is thick
                float flicker = 1.0 + twinkle * (1.6 - saturate(d.y * 1.5)) * sin(_Time.y * (1.3 + 2.6 * h2.z) + h.y * 40.0);
                // a layer fades out rather than alias when its cells get too small for the screen
                float keep = saturate((PI / 2.0 / cells / pixel - 4.0) / 4.0);
                return StarColour(h2.y) * (light * magnitude * flicker * keep);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float3 toSun = normalize(_SunDirection.xyz);
                float up = saturate(d.y);
                // the angle one pixel covers, taken before any branch
                float pixel = max(max(length(ddx(d)), length(ddy(d))), 1e-5);
                half3 sky = lerp(_Horizon.rgb, _Zenith.rgb, pow(up, 0.55));
                float sun = saturate(dot(d, toSun));
                sky += _SunColour.rgb * (pow(sun, 900.0) * 1.6 + pow(sun, 12.0) * 0.18) * _SunDisc * (1.0 - _Night);
                // a violet breath above the night horizon
                float band = (up - 0.2) / 0.15;
                sky += half3(0.018, 0.010, 0.034) * (exp(-band * band) * _Night);

                if (_Stars > 0.0 && d.y > 0.0)
                {
                    float clear = smoothstep(0.02, 0.24, d.y);
                    // the Milky Way: a ragged band along a great circle, split by a dark lane
                    float across = dot(d, float3(-0.813, 0.419, -0.404));
                    float wide = across / 0.2;
                    float way = exp(-wide * wide) * _MilkyWay;
                    float3 stars = 0;
                    if (way > 0.004)
                    {
                        float coarse = Noise3D(d * 7.0), fine = Noise3D(d * 19.0 + 4.1);
                        float lane = (across - (coarse - 0.5) * 0.14) / 0.045;
                        float body = saturate(coarse * 1.3 + fine * 0.7 - 0.6) * (1.0 - 0.7 * exp(-lane * lane) * fine);
                        stars += lerp(float3(0.18, 0.25, 0.48), float3(0.34, 0.31, 0.43), fine) * (way * (0.03 + 0.16 * body));
                    }
                    stars += StarLayer(d, 120.0, 0.07 + 0.3 * saturate(way), 0.85, 0.10, 0.55, 0.0, 0.0, pixel);
                    stars += StarLayer(d, 48.0, 0.09, 1.05, 0.25, 1.1, 0.10, 0.0, pixel);
                    stars += StarLayer(d, 14.0, 0.075, 1.5, 0.8, 2.6, 0.16, 0.07, pixel);
                    sky += stars * (clear * _Stars);
                }

                float moonCover = 0.0;
                if (_Night > 0.0)
                {
                    const float radius = 0.023;
                    float away = length(d - toSun);
                    moonCover = saturate((radius - away) / pixel + 0.5);
                    // two halos: a tight one and a wide faint one
                    sky += _SunColour.rgb * ((exp(-away / 0.035) * 0.14 + exp(-away / 0.17) * 0.05) * _Night * (1.0 - moonCover));
                    if (moonCover > 0.0)
                    {
                        float3 right = normalize(cross(float3(0, 1, 0), toSun));
                        float3 top = cross(toSun, right);
                        float2 m = float2(dot(d, right), dot(d, top)) / radius;
                        float3 ball = float3(m, sqrt(saturate(1.0 - dot(m, m))));
                        float lit = saturate(dot(ball, float3(0.50, 0.24, 0.83)) * 1.6 + 0.12);
                        float maria = smoothstep(0.42, 0.72, Noise3D(ball * 2.3 + 7.0));
                        float craters = Noise3D(ball * 6.5);
                        float3 face = _SunColour.rgb * ((1.35 - 0.34 * maria - 0.16 * craters) * (0.16 + 0.84 * lit));
                        sky = lerp(sky, face, moonCover * _Night);
                    }
                }

                if (d.y > 0.0)
                {
                    float2 uv = TT_CloudUV(d);
                    // thin high wisps
                    float wisp = TT_CloudNoise(uv * float2(0.55, 2.4) + 40.0);
                    sky = lerp(sky, _CloudColour.rgb, smoothstep(0.56, 0.86, wisp) * 0.3 * saturate(d.y * 5.0) * (0.3 + _Clouds));
                    // heaped clouds: brighter on the side that faces the sun, darker in the thick middle, a light rim around it
                    float n = TT_CloudNoise(uv);
                    float cover = TT_CloudCover(n, _Clouds);
                    float lit = saturate(0.6 + (n - TT_CloudNoise(uv + toSun.xz * 0.16)) * 3.5);
                    float core = smoothstep(1.12 - _Clouds, 1.45 - _Clouds, n + _Clouds * 0.25);
                    half3 cloud = _CloudColour.rgb * (0.78 + 0.24 * lit) * (1.0 - 0.14 * core);
                    float shine = max(_SunDisc * (1.0 - _Night), _Night * 0.6);
                    cloud += _SunColour.rgb * ((pow(sun, 6.0) * 0.12 + pow(sun, 24.0) * 0.2) * shine * (1.0 - cover * 0.8));
                    sky = lerp(sky, cloud, cover * saturate(d.y * 7.0));
                }

                // the far haze sits on the horizon, so distant ridges melt into the sky instead of meeting a band
                float haze = exp(-up * 11.0);
                // in thick air (fog) the low sky is veiled too, so ridges and clouds sit in the same murk
                float murk = saturate((_TT_AirNear.a - 0.001) / 0.005);
                haze = max(haze, murk * exp(-up * 3.0));
                sky = lerp(sky, _Ground.rgb, haze * 0.94);
                sky += TT_SunScatter(d) * haze;
                // the town's lamps light the air low down
                sky += half3(0.030, 0.016, 0.008) * (exp(-up * 14.0) * _Night);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
