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
        _FabricMap ("Fabric pattern", 2D) = "grey" {}
        _FabricRepeat ("Fabric repeats per metre", Float) = 2
        _FabricStrength ("Fabric pattern strength", Range(0, 1)) = 0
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
            float _Smoothness, _Family, _Rim, _FabricRepeat, _FabricStrength;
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
            TEXTURE2D(_FabricMap); SAMPLER(sampler_FabricMap);
            // Krea surface detail (DR-0031), set as globals by KreaSurfaces; off while _TTSurfaces is 0. One sampler for all.
            TEXTURE2D(_TTBrickMap); SAMPLER(sampler_TTBrickMap);
            TEXTURE2D(_TTRenderMap); TEXTURE2D(_TTAsphaltMap); TEXTURE2D(_TTPavingMap);
            TEXTURE2D(_TTCobbleMap); TEXTURE2D(_TTTileMap); TEXTURE2D(_TTSlateMap);
            float _TTSurfaces;
            // pools of light under the street lamps, painted by CityWorld; rect = origin x, z and 1/size (0 = no map)
            TEXTURE2D(_TT_LampMap); SAMPLER(sampler_TT_LampMap);
            float4 _TT_LampRect;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 surface : TEXCOORD1;
                half4 colour : COLOR;           // only the smooth distant land (family 17) is coloured by its vertices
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
                // object position of the triangle's first vertex: the same for both halves of a window pane
                nointerpolation float3 anchor : TEXCOORD6;
                // 0..1, one value per building: which plaster finish and tone its walls have
                nointerpolation float finish : TEXCOORD7;
                // xyz: the distant land's vertex colour, w: how much of it is grass or wood
                half4 land : TEXCOORD8;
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
                // a water material (16) is water whatever its mesh says
                o.family = _Family > 15.5 ? _Family : (input.surface.x > 0.5 ? round(input.surface.x) : _Family);
                o.anchor = input.positionOS.xyz;
                o.land = half4(input.colour.rgb, input.surface.y);
                // A generated building carries its value in TEXCOORD1.y (CityWorld); a placed model has 0 there and takes
                // one from where it stands.
                float2 origin = float2(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m23);
                o.finish = frac(input.surface.y + (dot(origin, origin) > 0.01 ? TT_Hash(origin * 4.0) : 0.0));
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            struct Surf
            {
                half3 albedo;
                half smoothness, metallic, porosity, wrap;
                float3 normal;
            };

            // a texture as a change about its own average, so that from far off the surface is as before
            half3 TT_Detail(TEXTURE2D_PARAM(map, repeatSampler), float2 uv)
            {
                half3 average = SAMPLE_TEXTURE2D_LOD(map, repeatSampler, float2(0.5, 0.5), 16).rgb;
                return min(SAMPLE_TEXTURE2D(map, repeatSampler, uv).rgb / max(average, 0.01), 2.5);
            }

            // family numbers: see surfaces.py
            Surf Surface(int family, half3 colour, float3 positionWS, float3 positionOS, float3 n, float finish)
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
                    // Finished render. Each building has one of three hand finishes and its own slight shade of its paint.
                    float tone = frac(finish * 17.77), warm = frac(finish * 31.31), kind = frac(finish * 7.13);
                    s.porosity = 0.7;
                    float mottle = TT_FilteredNoise3(positionWS * 2.2);
                    float blotch = TT_FilteredNoise3(positionWS * 0.23);
                    s.albedo *= (0.975 + 0.05 * mottle) * (0.96 + 0.08 * blotch) * (0.95 + 0.1 * tone);
                    s.albedo *= lerp(half3(1.02, 1.0, 0.97), half3(0.975, 1.0, 1.025), warm);
                    // walls are a little grubby where the street splashes them
                    float foot = saturate(1.0 - positionWS.y / 1.3) * (abs(n.y) < 0.5 ? 1.0 : 0.0);
                    s.albedo *= 1.0 - foot * (0.08 + 0.06 * blotch);
                    // relief: the wall is barely out of true over metres, and the finish is millimetres deep
                    float grain2;
                    float depth;
                    if (kind < 0.34)        // fine smooth stucco
                    {
                        s.smoothness = 0.18; depth = 0.0012;
                        grain2 = TT_FilteredNoise3(positionWS * 38.0);
                    }
                    else if (kind < 0.67)   // roughcast
                    {
                        s.smoothness = 0.1; depth = 0.004;
                        grain2 = TT_FilteredNoise3(positionWS * 21.0);
                    }
                    else                    // floated, in shallow horizontal strokes
                    {
                        s.smoothness = 0.14; depth = 0.003;
                        grain2 = TT_FilteredNoise3(positionWS * float3(5.0, 17.0, 5.0));
                    }
                    s.albedo *= 1.0 + (grain2 - 0.5) * depth * 12.0;
                    float height = 0.008 * TT_FilteredNoise3(positionWS * 0.9 + 11.3) + depth * grain2;
                    s.normal = TT_Bump(positionWS, n, height, 1.0);
                    if (_TTSurfaces > 0.5)
                        s.albedo *= lerp(half3(1, 1, 1), TT_Detail(TEXTURE2D_ARGS(_TTRenderMap, sampler_TTBrickMap), TT_Planar(positionWS, n) / 2.0), 0.7);
                }
                else if (family == 3 && n.y > 0.97 && positionWS.y < 0.3)
                {
                    // road marking: matte paint laid thick, rubbed thin where the tyres and the stones are
                    s.smoothness = 0.2; s.porosity = 0.3;
                    float2 p = positionWS.xz;
                    float stone = TT_FilteredNoise(p * 19.0 + 7.3);
                    float wear = TT_FilteredNoise(p * 2.7) * 0.55 + stone * 0.45;
                    s.albedo *= (0.95 + 0.08 * TT_FilteredNoise(p * 55.0)) * (1.0 - 0.3 * smoothstep(0.55, 0.8, wear));
                    s.normal = TT_Bump(positionWS, n, stone, 0.0025);
                }
                else if (family == 3)
                {
                    s.smoothness = 0.44; s.porosity = 0.1;
                    // the city builds its roofs from this family: slopes above the street get tiles, slate or patina
                    if (n.y > 0.15 && n.y < 0.97 && positionWS.y > 2.5)
                    {
                        bool patina = colour.g > colour.r * 1.3;
                        bool tile = colour.r > 0.4 && colour.r > colour.g * 1.3;
                        bool slate = colour.r < 0.42 && colour.b > colour.r * 1.03 && !patina;
                        if (tile || slate || patina)
                        {
                            float2 along = float2(-n.z, n.x) / max(length(n.xz), 1e-3);
                            float2 uv = float2(dot(positionWS.xz, along), positionWS.y / max(length(n.xz), 0.25));
                            float2 size = tile ? float2(0.30, 0.34) : slate ? float2(0.46, 0.30) : float2(0.62, 2.4);
                            float2 course = TT_Courses(uv, size, patina ? 0.02 : 0.012);
                            float weather = TT_FilteredNoise3(positionWS * 0.45);
                            s.albedo = colour * (0.66 + 0.36 * course.x) * (0.86 + 0.28 * course.y) * (0.9 + 0.2 * weather);
                            s.smoothness = tile ? 0.24 : slate ? 0.4 : 0.34;
                            s.porosity = tile ? 0.6 : slate ? 0.35 : 0.15;
                            if (patina) s.metallic = 0.12;
                            s.normal = TT_Bump(positionWS, n, course.x, tile ? 0.014 : 0.007);
                            if (_TTSurfaces > 0.5 && !patina)
                            {
                                half3 roof = tile ? TT_Detail(TEXTURE2D_ARGS(_TTTileMap, sampler_TTBrickMap), uv / 3.0)
                                                  : TT_Detail(TEXTURE2D_ARGS(_TTSlateMap, sampler_TTBrickMap), uv / 2.7);
                                s.albedo = colour * roof * (0.9 + 0.2 * weather);
                                s.normal = TT_Bump(positionWS, n, saturate(roof.g), 0.008);
                            }
                        }
                    }
                }
                else if (family == 4) { s.smoothness = 0.12; s.porosity = 0.15; s.albedo *= 0.96 + 0.08 * grain; }
                else if (family == 5)
                {
                    s.smoothness = 0.78; s.metallic = 0.85; s.porosity = 0.0;
                    if (colour.g > colour.r * 1.3)
                    {
                        // copper gone green: satin, streaked down the slope
                        float streak = TT_FilteredNoise(float2((positionWS.x + positionWS.z) * 2.3, positionWS.y * 0.35));
                        s.smoothness = 0.36; s.metallic = 0.15; s.porosity = 0.15;
                        s.albedo *= 0.84 + 0.32 * streak;
                    }
                }
                else if (family == 6)
                {
                    s.smoothness = 0.05; s.porosity = 0.9; s.wrap = 0.12;
                    s.albedo *= 0.93 + 0.14 * TT_FilteredNoise3(positionOS * 70.0);
                    if (_FabricStrength > 0.0)
                    {
                        // a woven pattern from three sides of the object (DR-0031). The palette colour stays the hue: the
                        // pattern is divided by its own average (its smallest mip), so from far off the cloth is as before.
                        float3 side = abs(TransformWorldToObjectNormal(n)); side /= side.x + side.y + side.z;
                        float3 p = positionOS * _FabricRepeat;
                        half3 weave = SAMPLE_TEXTURE2D(_FabricMap, sampler_FabricMap, p.zy).rgb * side.x
                                    + SAMPLE_TEXTURE2D(_FabricMap, sampler_FabricMap, p.xz).rgb * side.y
                                    + SAMPLE_TEXTURE2D(_FabricMap, sampler_FabricMap, p.xy).rgb * side.z;
                        half3 average = SAMPLE_TEXTURE2D_LOD(_FabricMap, sampler_FabricMap, float2(0.5, 0.5), 16).rgb;
                        s.albedo *= lerp(half3(1, 1, 1), min(weave / max(average, 0.01), 4.0), _FabricStrength);
                    }
                }
                else if (family == 7)
                {
                    float rings = TT_FilteredNoise(float2((positionOS.x + positionOS.z) * 34.0, positionOS.y * 3.0));
                    float plank = TT_FilteredNoise(float2((positionOS.x + positionOS.z) * 5.0, positionOS.y * 0.6));
                    s.albedo *= (0.84 + 0.3 * rings) * (0.93 + 0.14 * plank); s.smoothness = 0.36; s.porosity = 0.5;
                }
                else if (family == 9 && n.y > 0.9 && positionWS.y < 0.3)
                {
                    // cobbles: the old town's squares and streets
                    float2 stone = TT_Courses(positionWS.xz, float2(0.24, 0.19), 0.018);
                    float blot = TT_FilteredNoise(positionWS.xz * 0.35);
                    s.albedo = colour * lerp(0.66, 0.88 + 0.26 * stone.y, stone.x) * (0.92 + 0.16 * blot);
                    s.smoothness = lerp(0.08, 0.3, stone.x);
                    s.porosity = lerp(0.95, 0.6, stone.x);
                    s.normal = TT_Bump(positionWS, n, stone.x, 0.012);
                    if (_TTSurfaces > 0.5)
                    {
                        half3 sett = TT_Detail(TEXTURE2D_ARGS(_TTCobbleMap, sampler_TTBrickMap), positionWS.xz / 2.8);
                        s.albedo = colour * sett * (0.92 + 0.16 * blot);
                        s.normal = TT_Bump(positionWS, n, saturate(sett.g), 0.01);
                    }
                }
                else if (family == 8 || family == 9)
                {
                    bool brick = family == 8;
                    float2 c = TT_Courses(TT_Planar(positionWS, n), brick ? float2(0.34, 0.125) : float2(0.72, 0.36), brick ? 0.008 : 0.01);
                    half3 mortar = colour * 0.55 + half3(0.28, 0.26, 0.23);
                    s.albedo = lerp(mortar, colour * (0.86 + 0.28 * c.y), c.x);
                    s.albedo *= 0.92 + 0.16 * TT_FilteredNoise3(positionWS * 0.3);
                    s.smoothness = brick ? 0.1 : 0.16;
                    s.porosity = lerp(0.95, 0.72, c.x);
                    s.normal = TT_Bump(positionWS, n, c.x, brick ? 0.014 : 0.008);
                    if (_TTSurfaces > 0.5 && brick)
                    {
                        // the picture brings its own courses; its pale mortar sits back
                        half3 wall = TT_Detail(TEXTURE2D_ARGS(_TTBrickMap, sampler_TTBrickMap), TT_Planar(positionWS, n) / 1.55);
                        s.albedo = colour * wall * (0.92 + 0.16 * TT_FilteredNoise3(positionWS * 0.3));
                        s.normal = TT_Bump(positionWS, n, saturate(2.0 - wall.g), 0.006);
                    }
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
                        if (_TTSurfaces > 0.5)
                        {
                            half3 flags = TT_Detail(TEXTURE2D_ARGS(_TTPavingMap, sampler_TTBrickMap), positionWS.xz / 2.5);
                            s.albedo = colour * flags * (0.96 + 0.08 * TT_FilteredNoise(positionWS.xz * 1.1));
                            s.normal = TT_Bump(positionWS, n, saturate(flags.g), 0.005);
                        }
                    }
                }
                else if (family == 11)
                {
                    // Asphalt: bitumen with two sizes of stone in it, patchy over metres, with a few hair cracks. Every
                    // layer fades to its average before it gets smaller than a pixel.
                    s.smoothness = 0.14; s.porosity = 0.9;
                    float2 p = positionWS.xz;
                    float grit = TT_FilteredNoise(p * 55.0);
                    float stone = TT_FilteredNoise(p * 19.0 + 7.3);
                    float patchy = TT_FilteredNoise(p * 0.7);
                    float repair = TT_FilteredNoise(p * 0.13);
                    float chip = smoothstep(0.66, 0.9, stone);
                    s.albedo *= (0.91 + 0.1 * grit + 0.07 * stone + 0.1 * patchy) * (0.92 + 0.14 * repair);
                    s.albedo *= 1.0 + 0.2 * chip;
                    // cracks follow a contour of a slow noise, only in places, and only where a pixel can hold them.
                    // Kept hair-thin and rare: wider or denser they read as worms drawn on the road.
                    float line2 = abs(TT_Noise(p * 0.6 + TT_Noise(p * 2.3) * 0.5) - 0.5);
                    float fine = saturate(1.0 - max(fwidth(p.x), fwidth(p.y)) * 40.0);
                    float crack = (1.0 - smoothstep(0.0, 0.009, line2)) * smoothstep(0.62, 0.8, TT_Noise(p * 0.21 + 9.0)) * fine;
                    s.albedo *= 1.0 - 0.25 * crack;
                    s.smoothness += 0.08 * (repair - 0.5) + 0.1 * chip;
                    if (n.y > 0.9) s.normal = TT_Bump(positionWS, n, 0.004 * stone + 0.0015 * grit - 0.003 * crack, 1.0);
                    if (_TTSurfaces > 0.5)
                        s.albedo *= lerp(half3(1, 1, 1), TT_Detail(TEXTURE2D_ARGS(_TTAsphaltMap, sampler_TTBrickMap), p / 1.6), 0.75);
                }
                else if (family == 12)
                {
                    s.smoothness = 0.18; s.porosity = 0.25; s.wrap = 0.35;
                    s.albedo *= 0.84 + 0.32 * TT_FilteredNoise3(positionWS * 3.8);
                    // broad patches carry across a meadow or a hillside; some run to straw
                    float blot = TT_FilteredNoise(positionWS.xz * 0.055);
                    float dry = TT_FilteredNoise(positionWS.xz * 0.019 + 31.7);
                    s.albedo *= 0.86 + 0.28 * blot;
                    s.albedo *= lerp(half3(1, 1, 1), half3(1.14, 1.03, 0.78), saturate(dry * 2.0 - 1.0));
                }
                else if (family == 17)
                {
                    // Distant hills and mountains: the colour arrives blended across the mesh. Only broad, soft variation
                    // here (finish carries how green the place is).
                    s.smoothness = 0.04; s.porosity = 0.8; s.wrap = 0.18;
                    float broad = TT_FilteredNoise(positionWS.xz * 0.019 + 31.7);
                    float near2 = TT_FilteredNoise(positionWS.xz * 0.06);
                    s.albedo *= 1.0 + finish * (0.16 * (broad - 0.5) + 0.12 * (near2 - 0.5));
                }
                else if (family == 13) { s.smoothness = 0.28; s.porosity = 0.05; s.wrap = 0.22; }
                else if (family == 14) { s.smoothness = 0.38; s.porosity = 0.2; s.albedo *= 0.9 + 0.2 * TT_FilteredNoise(float2((positionOS.x + positionOS.z) * 55.0, positionOS.y * 8.0)); }
                else if (family == 15)
                {
                    s.smoothness = 0.5; s.porosity = 0.0;
                    // blue-grey panes are windows: darker and glossier than painted things
                    if (colour.b > colour.r + 0.03) { s.smoothness = 0.82; s.albedo *= 0.74; }
                }
                return s;
            }

            // The windows of a house are not all alike: some have the curtains drawn across, some a slatted blind, some stand
            // dark. Only upright panes above the shop fronts (so no car or shop window), and never the glowing material (screens).
            half3 BehindGlass(half3 albedo, float3 anchor, float3 positionWS, float3 n, float finish)
            {
                if (abs(n.y) > 0.3 || positionWS.y < 3.0 || _EmissionColor.r > 0.01) return albedo;
                float3 cell = floor(anchor / 1.5);
                float pick = TT_Hash(cell.xz + cell.y * 5.77 + finish * 91.0);
                if (pick < 0.16)                    // curtains, pale and warm
                    return lerp(albedo, lerp(half3(0.55, 0.47, 0.36), half3(0.5, 0.3, 0.24), frac(pick * 41.0)), 0.55);
                if (pick < 0.27)                    // a slatted blind; its slats fade to their average far off
                {
                    float slats = positionWS.y * 11.0;
                    float keep = saturate(1.0 - fwidth(slats) * 1.5);
                    float slat = lerp(0.5, smoothstep(0.35, 0.65, abs(frac(slats) - 0.5) * 2.0), keep);
                    return lerp(albedo, half3(0.52, 0.53, 0.5), 0.25 + 0.3 * slat);
                }
                return albedo * (0.82 + 0.36 * frac(pick * 7.3));
            }

            // What a pane mirrors: the sky with its clouds above, and below it the roofs of the houses across the way. It
            // moves with the viewer, which is what makes a flat blue rectangle read as glass.
            half3 Mirrored(float3 r)
            {
                half3 sky = lerp(_TT_AirFar.rgb, _TT_SkyZenith.rgb, saturate(r.y * 1.8));
                float cloud = smoothstep(0.55, 0.85, TT_FilteredNoise(r.xz / (abs(r.y) + 0.35) * 2.6));
                sky += cloud * _TT_AirFar.rgb * 0.45;
                float along = atan2(r.x, r.z) * 9.0;
                float roof = 0.04 + 0.26 * TT_Hash(float2(floor(along), 3.7));
                float soft = max(fwidth(r.y), 0.004);
                float houses = 1.0 - smoothstep(roof - soft, roof + soft, r.y);
                half3 across = _TT_AirFar.rgb * lerp(half3(0.34, 0.27, 0.22), half3(0.24, 0.27, 0.3), TT_Hash(float2(floor(along), 9.1)));
                return lerp(sky, across, houses * 0.85);
            }

            // Glass picks up the sky; at night some windows are lit and the lamps burn.
            half3 PaneLight(half3 colour, float3 anchor, float3 n, float3 viewDir)
            {
                bool lamp = colour.r > 0.8 && colour.b < colour.r * 0.76;
                bool pane = colour.b > colour.r + 0.03;
                float3 cell = floor(anchor / 1.5);
                float h1 = TT_Hash(cell.xz + cell.y * 17.37), h2 = TT_Hash(cell.zy + cell.x * 7.91 + 3.3);
                half3 glow = 0;
                if (pane && _TT_AirNear.a > 0.0)
                {
                    float3 r = reflect(-viewDir, n);
                    half3 seen = Mirrored(r) * (r.y < 0.0 ? 0.55 : 1.0);
                    float fresnel = pow(1.0 - saturate(dot(n, viewDir)), 3.0);
                    glow += seen * (0.17 + 0.55 * fresnel) * (0.75 + 0.5 * h2) * (1.0 - 0.75 * _TT_Night);
                }
                if (_TT_Night > 0.0)
                {
                    if (lamp) glow += colour * 2.4 * _TT_Night;
                    else if (pane)
                    {
                        // a lit room, not a lamp: it stays under the bloom threshold, so frames and shapes keep their edges
                        if (h1 > 0.62) glow += lerp(half3(1.0, 0.56, 0.22), half3(1.0, 0.8, 0.5), h2) * (0.42 + 0.42 * frac(h1 * 13.0)) * _TT_Night;
                    }
                    else if (colour.r > 0.6) glow += colour * 0.4 * _TT_Night;    // white strip lights; dark doors stay dark
                }
                return glow;
            }

            // slope of a moving noise field; flattens out before its waves get smaller than a pixel
            float2 WaveSlope(float2 p)
            {
                float2 fw = fwidth(p);
                float keep = saturate(1.0 - max(fw.x, fw.y) * 0.9);
                float h = TT_Noise(p);
                return float2(TT_Noise(p + float2(0.15, 0)) - h, TT_Noise(p + float2(0, 0.15)) - h) / 0.15 * keep;
            }

            // The river: its own deep colour, moving ripples, a restrained mirror of the sky and the sun's glitter.
            half4 Water(Varyings i)
            {
                float2 p = i.positionWS.xz;
                float t = _Time.y;
                float2 slope = WaveSlope(p * 0.11 + float2(t * 0.09, t * 0.04)) * 0.05
                             + WaveSlope(p * 0.47 + float2(-t * 0.21, t * 0.17)) * 0.07
                             + WaveSlope(p * 1.6 + float2(t * 0.55, t * 0.38)) * 0.045;
                slope *= 1.0 + _TT_Rain * 0.8;
                float3 n = normalize(float3(-slope.x, 1.0, -slope.y));
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 r = reflect(-viewDir, n);
                r.y = abs(r.y);
                half3 sky = _TT_AirNear.a > 0.0 ? lerp(_TT_AirFar.rgb, _TT_SkyZenith.rgb, saturate(r.y * 2.2)) : SampleSH(r);
                float fresnel = 0.03 + 0.97 * pow(1.0 - saturate(dot(n, viewDir)), 5.0);
                half3 body = _BaseColor.rgb * (SampleSH(float3(0, 1, 0)) + sun.color * (0.35 * sun.shadowAttenuation));
                half3 colour = lerp(body, sky * 0.82, min(fresnel * 0.9, 0.55));
                colour += sun.color * (pow(saturate(dot(r, sun.direction)), 220.0) * 0.9 * (1.0 - 0.7 * _TT_Night) * sun.shadowAttenuation);
                return half4(TT_ApplyAir(colour, i.positionWS, i.fog), 1);
            }

            // expanding rings where drops land
            float3 Ripples(float3 positionWS, float3 n)
            {
                float2 grid = positionWS.xz * 2.8, cell = floor(grid), local = frac(grid) - 0.5;
                float phase = frac(_Time.y * 1.4 + TT_Hash(cell));
                float2 centre = (float2(TT_Hash(cell + 3.1), TT_Hash(cell + 7.7)) - 0.5) * 0.4;
                float2 d = local - centre;
                float r = length(d), ring = sin(saturate(1.0 - abs(r - phase * 0.45) * 14.0) * 3.14159) * (1.0 - phase);
                float2 slope = d / max(r, 1e-3) * ring * 0.16 * _TT_Rain;
                return normalize(n + float3(slope.x, 0, slope.y));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                int family = (int)round(i.family);
                if (family == 16) return Water(i);
                float3 n = normalize(i.normalWS);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                bool horizon = family == 17;
                Surf s = Surface(family, horizon ? i.land.rgb : base.rgb, i.positionWS, i.positionOS, n, horizon ? i.land.a : i.finish);
                s.smoothness = saturate(s.smoothness + _Smoothness);
                if (family == 15 && base.b > base.r + 0.03) s.albedo = BehindGlass(s.albedo, i.anchor, i.positionWS, n, i.finish);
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
                    // far ground and grass darken but do not turn into mirrors
                    float gloss = family == 12 ? 0.3 : lerp(0.66, 0.6, upward);
                    // a wet street is darker than a dry one; without this the grey sky in it reads as snow
                    s.albedo *= 1.0 - 0.22 * w * upward;
                    s.smoothness = lerp(s.smoothness, max(s.smoothness, gloss), w * 0.88 * saturate(1.6 - dist / 300.0));
                    if (n.y > 0.94 && (family == 9 || family == 10 || family == 11))
                    {
                        // filtered, and gone by 150 m: pixel-sized puddles mirroring a grey sky read as snow
                        float pool = TT_FilteredNoise(i.positionWS.xz * 0.28) * 0.72 + TT_FilteredNoise(i.positionWS.xz * 1.05) * 0.28;
                        float puddleKeep = saturate(1.6 - dist / 100.0);
                        float threshold = 1.0 - _TT_Puddles * 0.62;
                        float dampRim = smoothstep(threshold - 0.08, threshold + 0.01, pool) * wet * puddleKeep;
                        float m = smoothstep(threshold, threshold + 0.12, pool) * wet * puddleKeep;
                        s.albedo *= 1.0 - 0.16 * dampRim - 0.24 * m;
                        s.smoothness = lerp(s.smoothness, 0.76, dampRim * 0.5);
                        s.smoothness = lerp(s.smoothness, 0.8, m);
                        s.normal = normalize(lerp(s.normal, n, m));
                        float rippleKeep = saturate(1.0 - dist / 40.0);
                        if (m > 0.01 && _TT_Rain > 0.01 && rippleKeep > 0.01)
                            s.normal = normalize(lerp(s.normal, Ripples(i.positionWS, s.normal), m * rippleKeep));
                    }
                }

                // A pitched roof is one flat facet: a glossy one that lines up with the sun flares as a whole, pure white,
                // even under an overcast sky. Roof slopes stay satin, wet or dry.
                if ((family == 3 || family == 5) && n.y > 0.15 && n.y < 0.97 && i.positionWS.y > 2.5)
                {
                    s.smoothness = min(s.smoothness, 0.45);
                    s.metallic = min(s.metallic, 0.25);
                }

                // moonlight must not flare off flat roofs
                s.smoothness = min(s.smoothness, lerp(1.0, family == 15 || wet > 0.5 ? 0.8 : 0.35, _TT_Night));
                if (family == 12 || family == 17) s.albedo *= 1.0 - 0.3 * _TT_Night;    // lawns and hills stay behind the lit town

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

                // The authored town models light lamps and shop interiors with one strongly emissive material. A lamp
                // (the near-white lamp colour, or a saturated signal colour) may burn; a window's back wall and the goods
                // in it are large surfaces that would clip to flat white, so they glow dimly and warm instead.
                bool glowMaterial = _EmissionColor.r > 1.0;
                // Near-white burns only above the shop fronts: below them it is a lit window back wall, not a lamp.
                bool burns = (base.r > 0.95 && base.g > 0.75 && i.positionWS.y > 3.6) || min(base.r, min(base.g, base.b)) < 0.2 * max(base.r, max(base.g, base.b));
                if (glowMaterial && !burns) data.emission = base.rgb * half3(1.0, 0.85, 0.64) * lerp(0.22, 0.68, _TT_Night);
                else if (family == 15) data.emission += PaneLight(base.rgb, i.anchor, n, viewDir);
                if (_TT_Night > 0.0 && _TT_LampRect.z > 0.0)
                {
                    float pool = SAMPLE_TEXTURE2D(_TT_LampMap, sampler_TT_LampMap, (i.positionWS.xz - _TT_LampRect.xy) * _TT_LampRect.zw).r;
                    data.emission += s.albedo * half3(1.0, 0.72, 0.38) * (pool * 1.4 * _TT_Night * saturate(1.0 - i.positionWS.y / 6.0));
                }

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
                colour.rgb = TT_ApplyAir(colour.rgb, i.positionWS, input.fogCoord);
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
