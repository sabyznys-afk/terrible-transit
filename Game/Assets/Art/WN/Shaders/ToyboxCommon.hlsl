#ifndef TT_TOYBOX_COMMON_INCLUDED
#define TT_TOYBOX_COMMON_INCLUDED

// Weather globals, set by TerribleTransit.WN.ToyboxWeather. All zero means a dry, clear day.
float _TT_Wetness;              // 0..1 how wet exposed surfaces are
float _TT_Puddles;              // 0..1 how much of the flat ground holds water
float _TT_Rain;                 // 0..1 rain falling now (ripples, drops on glass)
float _TT_ShelterCount;
float4x4 _TT_Shelter[8];        // world to unit box: inside stays dry (bus cabin, shop interior, under a canopy)
float _TT_Night;                // 0..1: windows and street lamps light up

// Air and sky, set with the weather. A density of zero means no weather controller: Unity's own fog is used.
float4 _TT_AirNear;             // rgb: haze colour close by, a: density per metre
float4 _TT_AirFar;              // rgb: colour of the far distance and the sky's horizon, a: most it may ever hide
float4 _TT_AirParams;           // x: thinning with height (1/m), y: clear distance (m), z: glow toward the sun,
                                // w: how much of the density a high viewpoint loses (0..1)
float4 _TT_SunDir;              // xyz: direction to the sun or moon
float4 _TT_SunGlow;             // rgb: colour of that glow
float4 _TT_SkyZenith;           // rgb: top of the sky, for reflections

bool TT_Sheltered(float3 positionWS)
{
    for (int i = 0; i < (int)_TT_ShelterCount; i++)
    {
        float3 p = mul(_TT_Shelter[i], float4(positionWS, 1.0)).xyz;
        if (all(abs(p) <= 0.5)) return true;
    }
    return false;
}

// 0..1 for the whole-number cell that holds p. Integer arithmetic: it is as good far from the origin as at it. (A
// frac(p * k) hash runs out of float bits a few hundred metres out, and the fine noise turns into stripes, then flat.)
float TT_Hash(float2 p)
{
    uint2 q = asuint(int2(floor(p)));
    uint n = (q.x * 1597334673u) ^ (q.y * 3812015801u);
    n ^= n >> 16; n *= 0x7feb352du;
    n ^= n >> 15; n *= 0x846ca68bu;
    n ^= n >> 16;
    return float(n >> 8) * (1.0 / 16777216.0);
}

float TT_Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(TT_Hash(i), TT_Hash(i + float2(1, 0)), f.x),
                lerp(TT_Hash(i + float2(0, 1)), TT_Hash(i + float2(1, 1)), f.x), f.y);
}

float TT_Noise3(float3 p)
{
    return (TT_Noise(p.xy) + TT_Noise(p.yz + 17.1) + TT_Noise(p.zx + 41.7)) / 3.0;
}

// The cloud deck. The sky draws it and the sun shafts are cut by it, so both must use these.
float TT_WispNoise(float2 uv)
{
    return TT_Noise(uv) * 0.52 + TT_Noise(uv * 2.3 + 5.1) * 0.27 + TT_Noise(uv * 5.1 + 11.7) * 0.14 + TT_Noise(uv * 11.3 + 2.9) * 0.07;
}

float TT_CloudNoise(float2 uv)
{
    // the heaps are drawn on a bent sheet: ragged, billowing edges instead of soft round smudges
    uv += (float2(TT_Noise(uv * 2.6 + 3.7), TT_Noise(uv * 2.6 + 17.2)) - 0.5) * 0.28;
    return TT_Noise(uv) * 0.52 + TT_Noise(uv * 2.3 + 5.1) * 0.27 + TT_Noise(uv * 5.1 + 11.7) * 0.14 + TT_Noise(uv * 11.3 + 2.9) * 0.07;
}

// where a view direction meets the deck, drifting with time
float2 TT_CloudUV(float3 direction)
{
    return direction.xz / (max(direction.y, 0.0) + 0.14) * 1.25 + _Time.y * float2(0.0035, 0.0012);
}

// 0..1 how solid the heaped cloud is for a noise value and a cover setting
float TT_CloudCover(float noise, float clouds)
{
    return smoothstep(1.0 - clouds, 1.24 - clouds, noise + clouds * 0.25);
}

// Frequency-filtered noise: smoothly fades toward 0.5 as the pixel footprint exceeds Nyquist, avoiding moire and shimmer.
float TT_FilteredNoise(float2 p)
{
    float2 fw = fwidth(p);
    float keep = saturate(1.0 - max(fw.x, fw.y) * 1.1);
    return lerp(0.5, TT_Noise(p), keep);
}

float TT_FilteredNoise3(float3 p)
{
    float3 fw = fwidth(p);
    float keep = saturate(1.0 - max(fw.x, max(fw.y, fw.z)) * 1.1);
    return lerp(0.5, TT_Noise3(p), keep);
}

// light scattered toward the viewer when looking near the sun; the sky and the haze add the same amount
float3 TT_SunScatter(float3 direction)
{
    float toward = saturate(dot(direction, _TT_SunDir.xyz));
    float t2 = toward * toward, t4 = t2 * t2;
    return _TT_SunGlow.rgb * (t4 * t4 * _TT_AirParams.z);
}

// The mean density along a sight line between two heights, as a share of the ground's. The air thins exponentially
// with height, so this is the mean of that exponential over the line, over a thin even veil that reaches any height:
// far mountains are hidden by their distance even where they rise out of the ground mist. A viewer high up looks down
// through the mist rather than along it, and gets less of it (_TT_AirParams.w), so the city stays readable from above.
float TT_AirThickness(float eyeY, float targetY)
{
    float k = _TT_AirParams.x;
    float a = k * max(eyeY, 0.0), b = k * max(targetY, 0.0);
    float mean = abs(b - a) < 0.01 ? exp(-0.5 * (a + b)) : (exp(-a) - exp(-b)) / (b - a);
    float high = saturate((eyeY - 30.0) / 300.0);
    return lerp(mean, 1.0, 0.1) * (1.0 - _TT_AirParams.w * high);
}

// How much of a surface the air hides (never all of it) and the colour it hides it with.
void TT_Air(float3 positionWS, out float amount, out float3 air)
{
    float3 ray = positionWS - _WorldSpaceCameraPos;
    float dist = length(ray);
    float thickness = TT_AirThickness(_WorldSpaceCameraPos.y, positionWS.y);
    amount = _TT_AirFar.a * (1.0 - exp(-_TT_AirNear.a * max(dist - _TT_AirParams.y, 0.0) * thickness));
    air = lerp(_TT_AirNear.rgb, _TT_AirFar.rgb, saturate(dist / 2500.0)) + TT_SunScatter(ray / max(dist, 1e-3));
    // Aerial perspective: past the town, the ranges step back toward the colour of the sky's horizon, so each ridge
    // is paler than the one before it and the last one melts into the sky.
    float remote = smoothstep(1500.0, 4500.0, dist) * 0.38;
    amount += remote * (1.0 - amount);
}

// Haze with a depth gradient; falls back to Unity's fog where no weather is set. Orthographic map views stay clear.
half3 TT_ApplyAir(half3 colour, float3 positionWS, float fogCoord)
{
    if (_TT_AirNear.a <= 0.0) return MixFog(colour, fogCoord);
    if (unity_OrthoParams.w > 0.5) return colour;
    float amount; float3 air;
    TT_Air(positionWS, amount, air);
    return lerp(colour, air, amount);
}

// planar coordinates of a wall or floor, chosen by its normal (metres)
float2 TT_Planar(float3 p, float3 n)
{
    float3 a = abs(n);
    if (a.y > a.x && a.y > a.z) return p.xz;
    return a.x > a.z ? p.zy : p.xy;
}

// bends a normal by a height field using fine screen derivatives (no 2x2 quad blocks); strength is height in metres
float3 TT_Bump(float3 positionWS, float3 n, float height, float strength)
{
#if SHADER_TARGET >= 50
    float3 dpdx = ddx_fine(positionWS), dpdy = ddy_fine(positionWS);
    float dhdx = ddx_fine(height) * strength, dhdy = ddy_fine(height) * strength;
#else
    float3 dpdx = ddx(positionWS), dpdy = ddy(positionWS);
    float dhdx = ddx(height) * strength, dhdy = ddy(height) * strength;
#endif
    float3 r1 = cross(dpdy, n), r2 = cross(n, dpdx);
    float det = dot(dpdx, r1);
    if (abs(det) < 1e-10) return n;
    float3 gradient = sign(det) * (dhdx * r1 + dhdy * r2);
    return normalize(abs(det) * n - gradient + n * 1e-8);
}

// running-bond courses: x = 1 on a block face, 0 in the joint; y = a random value per block
float2 TT_Courses(float2 uv, float2 size, float joint)
{
    float row = floor(uv.y / size.y);
    float x = uv.x / size.x + 0.5 * fmod(abs(row), 2.0);
    float2 cell = float2(floor(x), row);
    float2 local = float2(frac(x) * size.x, frac(uv.y / size.y) * size.y);
    float2 edge = min(local, size - local);
    float2 width = max(fwidth(uv), 1e-4);
    float face = saturate((edge.x - joint) / width.x + 0.5) * saturate((edge.y - joint) / width.y + 0.5);
    // far away the pattern fades to its average instead of shimmering
    float fade = saturate(max(width.x, width.y) / (size.y * 0.5));
    return float2(lerp(face, 0.85, fade), lerp(TT_Hash(cell), 0.5, fade));
}

#endif
