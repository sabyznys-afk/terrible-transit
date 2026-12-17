#ifndef TT_TOON_INPUT_INCLUDED
#define TT_TOON_INPUT_INCLUDED

// G02 toon kit (CANDIDATE, awaiting owner approval). One material block shared by every pass of TerribleTransit/Toon,
// so the SRP batcher sees the same UnityPerMaterial layout in each pass. _BaseMap, _BaseColor and _Cutoff keep the names URP's
// own DepthOnly, DepthNormals and ShadowCaster includes expect.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _ShadeColor;       // colour of the lit-but-shaded band (multiplies the albedo)
    half4 _DeepShadeColor;   // colour of the darkest band
    half4 _SpecColor;
    half4 _RimColor;
    half4 _EmissionColor;
    half4 _OutlineColor;
    half _Cutoff;
    half _Threshold;         // n.l where the first band edge sits
    half _Threshold2;        // where the second (deep) band edge sits
    half _Softness;          // band edge width: small = hard comic edge
    half _SpecSize;          // 0 = no highlight, 1 = whole surface
    half _RimPower;
    half _RimAmount;
    half _AmbientMix;
    half _ReceiveShadows;
    half _OutlineWidth;      // screen-relative, 0 = off
CBUFFER_END

#endif
