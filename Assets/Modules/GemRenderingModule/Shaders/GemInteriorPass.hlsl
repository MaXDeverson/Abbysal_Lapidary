#ifndef GEM_INTERIOR_PASS_INCLUDED
#define GEM_INTERIOR_PASS_INCLUDED

#include "GemInput.hlsl"

// The face of the cube being drawn, in the order of CubemapFace.
int _GemInteriorFace;

struct InteriorAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
};

struct InteriorVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionGem : TEXCOORD0;
    float3 normalGem : TEXCOORD1;
    float3 positionFacet : TEXCOORD2;
};

// The axes every graphics API agrees on for the faces of a cube; the second one points to the last row of the texture.
static const float3 FaceRight[6] =
{
    float3(0, 0, -1), float3(0, 0, 1), float3(1, 0, 0), float3(1, 0, 0), float3(1, 0, 0), float3(-1, 0, 0)
};

static const float3 FaceDown[6] =
{
    float3(0, -1, 0), float3(0, -1, 0), float3(0, 0, 1), float3(0, 0, -1), float3(0, -1, 0), float3(0, -1, 0)
};

static const float3 FaceForward[6] =
{
    float3(1, 0, 0), float3(-1, 0, 0), float3(0, 1, 0), float3(0, -1, 0), float3(0, 0, 1), float3(0, 0, -1)
};

InteriorVaryings InteriorVertex(InteriorAttributes input)
{
    const float nearPlane = 1e-3;

    InteriorVaryings output;
    float3 scale = ObjectScale();
    float3 positionMetric = input.positionOS.xyz * scale;
    output.positionGem = (positionMetric - _GemInteriorCentre.xyz) / _GemInteriorCentre.w;
    output.normalGem = input.normalOS / scale;
    output.positionFacet = positionMetric / _FacetSize;

    float depth = dot(output.positionGem, FaceForward[_GemInteriorFace]);
    float down = dot(output.positionGem, FaceDown[_GemInteriorFace]);
    output.positionCS.x = dot(output.positionGem, FaceRight[_GemInteriorFace]);
    #if UNITY_UV_STARTS_AT_TOP
        output.positionCS.y = -down;
    #else
        output.positionCS.y = down;
    #endif
    #if UNITY_REVERSED_Z
        output.positionCS.z = nearPlane;
    #else
        output.positionCS.z = depth - 2 * nearPlane;
    #endif
    output.positionCS.w = depth;
    return output;
}

float3 Hash(float3 cell)
{
    cell = frac(cell * float3(0.1031, 0.1030, 0.0973));
    cell += dot(cell, cell.yxz + 33.33);
    return frac((cell.xxy + cell.yxx) * cell.zyx);
}

// A direction of its own for every cell of a Voronoi pattern: flat facets with random tilts.
float3 FacetTilt(float3 position)
{
    float3 origin = floor(position);
    float3 nearest = 0;
    float nearestDistance = 1e9;
    for (int x = -1; x <= 1; x++)
    for (int y = -1; y <= 1; y++)
    for (int z = -1; z <= 1; z++)
    {
        float3 cell = origin + float3(x, y, z);
        float3 offset = cell + Hash(cell) - position;
        float distance = dot(offset, offset);
        if (distance < nearestDistance)
        {
            nearestDistance = distance;
            nearest = cell;
        }
    }

    return Hash(nearest + 71.7) * 2 - 1;
}

float4 InteriorFragment(InteriorVaryings input) : SV_Target
{
    float3 normal = normalize(input.normalGem);
    normal = normalize(normal + FacetTilt(input.positionFacet) * _FacetStrength);
    return float4(normal, length(input.positionGem));
}

#endif
