#ifndef GEM_INPUT_INCLUDED
#define GEM_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

CBUFFER_START(UnityPerMaterial)
    half4 _Color;
    float _ColorDistance;
    half _BodyGlow;
    half _Transparency;
    float _Ior;
    float _Dispersion;
    half _Brilliance;
    half _Sparkle;
    half _Bounces;
    half _Softness;
    half _Reflection;
    half _Iridescence;
    float _FacetSize;
    float _FacetStrength;
    half _EnvironmentIntensity;
    float _EnvironmentRotation;
    float _BackgroundDistance;

    // Where the walls are seen from, in stone space before it is centred (xyz), and the size of one unit of stone space
    // in the world (w); zero while there is no interior.
    float4 _GemInteriorCentre;
CBUFFER_END

// Stone space: the axes of the object, its centre at zero, the furthest point of its surface one unit away. The scale of
// the object is already in it, so that light bends by the same angles as in the world.

float3 ObjectScale()
{
    float4x4 m = GetObjectToWorldMatrix();
    return float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
}

#endif
