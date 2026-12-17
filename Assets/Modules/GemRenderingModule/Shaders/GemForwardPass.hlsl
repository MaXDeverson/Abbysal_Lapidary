#ifndef GEM_FORWARD_PASS_INCLUDED
#define GEM_FORWARD_PASS_INCLUDED

#include "GemInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

// Steps to find the wall a ray hits. Exact as soon as the right facet is found, which takes two or three for most rays.
#define WALL_STEPS 4

TEXTURECUBE(_GemInterior);
TEXTURECUBE(_Environment);
SAMPLER(sampler_Environment);

struct GemAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct GemVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float3 positionOS : TEXCOORD2;
    half fogFactor : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

// What stays the same for every ray of a pixel.
struct GemContext
{
    float3x3 gemToWorld;    // the axes of the stone, in its columns
    float unit;             // one unit of stone space in the world
    float2 rotation;        // sine and cosine of the turn of the environment
    float3 viewRayWS;
    Light light;
};

GemVaryings GemVertex(GemAttributes input)
{
    GemVaryings output = (GemVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    output.positionOS = input.positionOS.xyz;
    output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

// The part of the light a border between two clear materials reflects; everything past the critical angle.
// eta: the index on the side of the ray over the index on the other side.
float Fresnel(float cosIn, float eta)
{
    float sinOutSquared = eta * eta * (1 - cosIn * cosIn);
    if (sinOutSquared >= 1)
        return 1;

    float cosOut = sqrt(1 - sinOutSquared);
    float parallel = (cosIn - eta * cosOut) / (cosIn + eta * cosOut);
    float perpendicular = (eta * cosIn - cosOut) / (eta * cosIn + cosOut);
    return 0.5 * (parallel * parallel + perpendicular * perpendicular);
}

half3 SampleEnvironment(GemContext gem, float3 directionWS, half lod)
{
    float3 direction = float3(
        directionWS.x * gem.rotation.y - directionWS.z * gem.rotation.x,
        directionWS.y,
        directionWS.x * gem.rotation.x + directionWS.z * gem.rotation.y);
    return SAMPLE_TEXTURECUBE_LOD(_Environment, sampler_Environment, direction, lod).rgb * _EnvironmentIntensity;
}

// A flash where the ray comes straight from the main light.
half3 SampleLight(GemContext gem, float3 directionWS, half sharpness)
{
    half alignment = saturate(dot(directionWS, gem.light.direction));
    return gem.light.color * (pow(alignment, sharpness) * _Sparkle);
}

// The picture behind the stone in the direction the light comes from; the surroundings where the screen ends.
half3 SampleBackground(GemContext gem, float3 positionWS, float3 directionWS)
{
    half3 around = SampleEnvironment(gem, directionWS, 2);

    float4 positionCS = TransformWorldToHClip(positionWS + directionWS * _BackgroundDistance);
    if (positionCS.w <= 0)
        return around;

    float4 screen = ComputeScreenPos(positionCS);
    float2 uv = screen.xy / screen.w;
    float2 toEdge = min(uv, 1 - uv);
    half isOnScreen = saturate(min(toEdge.x, toEdge.y) * 12);
    return lerp(around, SampleSceneColor(saturate(uv)), isOnScreen);
}

// Normal of the wall in a direction from the centre (xyz) and how far it is (w).
float4 SampleWall(float3 direction, float lod)
{
    float4 ball = float4(normalize(direction), 1);
    if (_GemInteriorCentre.w <= 0)
        return ball;

    float4 wall = SAMPLE_TEXTURECUBE_LOD(_GemInterior, sampler_TrilinearClamp, direction, lod);
    return dot(wall.xyz, wall.xyz) > 0.1 ? float4(normalize(wall.xyz), wall.w) : ball;
}

// Goes from a point inside to the wall: every sample gives the plane of one facet, and the nearest plane ahead is the
// wall of a convex stone.
float FindWall(float3 position, float3 direction, float lod, out float3 normal)
{
    float toCentre = dot(position, direction);
    float distance = sqrt(max(toCentre * toCentre - dot(position, position) + 1, 0)) - toCentre;
    normal = direction;

    for (int i = 0; i < WALL_STEPS; i++)
    {
        float3 guess = normalize(position + direction * distance);
        float4 wall = SampleWall(guess, lod);
        float facing = dot(wall.xyz, direction);
        if (facing <= 1e-2)
        {
            // Past the far side already, over a facet the ray cannot hit from inside.
            distance *= 0.6;
            continue;
        }

        float planeDistance = max(dot(wall.xyz, guess * wall.w - position) / facing, 1e-3);
        if (planeDistance < distance || i == 0)
        {
            distance = min(distance, planeDistance);
            normal = wall.xyz;
        }
    }

    return distance;
}

// How blurred the walls have to be for their smallest details not to flicker between the pixels.
float GetWallLod(float3 position)
{
    float width, height;
    _GemInterior.GetDimensions(width, height);
    float pixel = max(length(ddx(position)), length(ddy(position)));
    return max(log2(max(pixel * width * 0.5, 1e-4)), 0) + _Softness;
}

// The colour is what is left of white light after the colour distance. A clearer stone also has a thinner colour.
half3 GetAbsorption()
{
    return -log(max(_Color.rgb, 1e-3)) / _ColorDistance * lerp(1, 0.45, _Transparency);
}

// How blurred the surroundings have to be when the pixels next to each other look at different parts of them. Without
// it small facets turn into noise that flickers as the stone moves.
float GetSpreadLod(float3 direction)
{
    const float lodOfWholeSphere = 5;
    const float maxLod = 3.5;

    // The smaller of the two: on the edge between two facets only one of them jumps, and an edge has to stay sharp.
    float spread = min(length(ddx(direction)), length(ddy(direction)));
    return clamp(lodOfWholeSphere + log2(max(spread, 1e-4)), 0, maxLod);
}

// A facet that shows a whole lamp would be a white hole: its light is held at a level where the colour is still seen.
half3 LimitGlare(half3 light)
{
    const half brightest = 4;
    return light / (1 + light / brightest);
}

// Light that comes out of the stone towards the eye, for a ray that has just entered it.
half3 TraceInside(GemContext gem, float3 position, float3 direction, float lod)
{
    half3 absorption = GetAbsorption();
    half3 glow = _Color.rgb * _BodyGlow * _EnvironmentIntensity;
    float3 ior = _Ior + _Dispersion * float3(-0.5, 0, 0.5);

    half3 light = 0;
    half3 throughput = 1;
    float outsideLod = 0;
    int bounces = (int)_Bounces;
    for (int i = 0; i < bounces; i++)
    {
        float3 normal;
        float distance = FindWall(position, direction, lod, normal);
        position += direction * distance;

        half3 kept = exp(-absorption * (distance * gem.unit));
        light += throughput * (1 - kept) * glow;
        throughput *= kept;

        float reflected = Fresnel(saturate(dot(direction, normal)), _Ior);
        float3 bounced = reflect(direction, normal);
        outsideLod = max(outsideLod, GetSpreadLod(bounced));

        // Each colour bends by its own angle; refract gives zero for the ones that cannot leave.
        float3 red = refract(direction, -normal, ior.r);
        float3 green = refract(direction, -normal, ior.g);
        float3 blue = refract(direction, -normal, ior.b);
        half3 leaves = half3(dot(red, red), dot(green, green), dot(blue, blue)) > 0.5;

        if (any(leaves > 0))
        {
            float3 greenWS = mul(gem.gemToWorld, leaves.g > 0 ? green : red);
            half3 outside;
            outside.r = SampleEnvironment(gem, mul(gem.gemToWorld, red), outsideLod).r;
            outside.g = SampleEnvironment(gem, greenWS, outsideLod).g;
            outside.b = SampleEnvironment(gem, mul(gem.gemToWorld, blue), outsideLod).b;
            outside = LimitGlare(outside * _Brilliance) + SampleLight(gem, greenWS, 300) * 4;

            light += throughput * leaves * (1 - reflected) * outside;
        }

        throughput *= lerp(1, reflected, leaves);
        direction = bounced;

        // Every bounce splits the picture into smaller pieces: past the size of a pixel they would only be noise.
        lod += 0.5;
    }

    // What still goes around inside leaves in the end.
    half3 rest = LimitGlare(SampleEnvironment(gem, mul(gem.gemToWorld, direction), outsideLod + 1) * _Brilliance);
    return light + throughput * rest;
}

// What is seen straight through the stone. It bends less than the light above: past the critical angle of a real stone
// there would be nothing to see.
half3 LookThrough(GemContext gem, float3 position, float3 normalWS, float lod)
{
    const float clearIor = 1.2;

    float3 direction = mul(refract(gem.viewRayWS, normalWS, 1 / clearIor), gem.gemToWorld);
    float3 normal;
    float distance = FindWall(position, direction, lod, normal);
    float3 leaving = refract(direction, -normal, clearIor);
    if (dot(leaving, leaving) < 0.5)
        leaving = direction;

    float3 exitMetric = (position + direction * distance) * gem.unit + _GemInteriorCentre.xyz;
    float3 exitWS = mul(gem.gemToWorld, exitMetric) + GetObjectToWorldMatrix()._m03_m13_m23;
    return SampleBackground(gem, exitWS, mul(gem.gemToWorld, leaving)) * exp(-GetAbsorption() * (distance * gem.unit));
}

half4 GemFragment(GemVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    float3 normalWS = normalize(input.normalWS);

    // A smoothed normal may turn away from the eye near the outline.
    float facing = dot(normalWS, viewWS);
    if (facing < 0.02)
    {
        normalWS = normalize(normalWS + viewWS * (0.02 - facing));
        facing = saturate(dot(normalWS, viewWS));
    }

    float4x4 objectToWorld = GetObjectToWorldMatrix();
    float3 scale = ObjectScale();
    float3 positionMetric = input.positionOS * scale;

    GemContext gem;
    gem.gemToWorld = (float3x3)objectToWorld;
    gem.gemToWorld._m00_m10_m20 /= scale.x;
    gem.gemToWorld._m01_m11_m21 /= scale.y;
    gem.gemToWorld._m02_m12_m22 /= scale.z;
    gem.unit = _GemInteriorCentre.w > 0 ? _GemInteriorCentre.w : max(length(positionMetric), 1e-5);
    gem.viewRayWS = -viewWS;
    gem.light = GetMainLight();
    sincos(radians(_EnvironmentRotation), gem.rotation.x, gem.rotation.y);

    // The surface: a clear mirror with a thin film on it.
    float reflected = Fresnel(facing, 1 / _Ior);
    float3 mirrorWS = reflect(-viewWS, normalWS);
    half3 film = 1 + _Iridescence * cos(TWO_PI * (facing * 1.6 + half3(0, 0.33, 0.67)));
    half3 surface = SampleEnvironment(gem, mirrorWS, 0) * film + SampleLight(gem, mirrorWS, 900) * 20;

    float3 rayWS = refract(-viewWS, normalWS, 1 / _Ior);
    float3 position = (positionMetric - _GemInteriorCentre.xyz) / gem.unit;
    float lod = GetWallLod(position);
    half3 inside = TraceInside(gem, position, mul(rayWS, gem.gemToWorld), lod);

    // The dark facets open up first, the ones that flash stay: a clear stone still sparkles.
    if (_Transparency > 0)
    {
        half flash = smoothstep(0.15, 1, Max3(inside.r, inside.g, inside.b));
        inside = lerp(inside, LookThrough(gem, position, normalWS, lod), _Transparency * (1 - flash));
    }

    half3 color = inside * (1 - reflected) + surface * reflected * _Reflection;
    return half4(MixFog(color, input.fogFactor), 1);
}

#endif
