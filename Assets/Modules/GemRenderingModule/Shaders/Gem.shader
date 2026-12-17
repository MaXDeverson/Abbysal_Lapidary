// A transparent faceted stone: the view ray is refracted into it, bounces off its inner walls and leaves split into
// colours. The walls come from GemInterior on the same object; without it the inside is taken for a ball.
Shader "Game/Gem"
{
    Properties
    {
        [Header(Colour)]
        [MainColor] _Color ("Colour", Color) = (0.55, 0.18, 0.8, 1)
        _ColorDistance ("Colour Depth (world units)", Range(0.001, 1)) = 0.07
        _BodyGlow ("Body Glow", Range(0, 1)) = 0.1
        _Transparency ("Transparency", Range(0, 1)) = 0

        [Header(Brilliance)]
        _Ior ("Refraction Index", Range(1.1, 2.8)) = 2
        _Dispersion ("Fire (colour split)", Range(0, 0.3)) = 0.1
        _Brilliance ("Brilliance", Range(0, 5)) = 3
        _Sparkle ("Sparkle", Range(0, 5)) = 1
        [IntRange] _Bounces ("Inner Bounces", Range(1, 6)) = 4
        _Softness ("Softness", Range(0, 4)) = 0.25

        [Header(Surface)]
        _Reflection ("Surface Reflection", Range(0, 3)) = 0.6
        _Iridescence ("Iridescence", Range(0, 1)) = 0.2

        [Header(Inner facets)]
        _FacetSize ("Size (world units)", Range(0.001, 0.2)) = 0.03
        _FacetStrength ("Strength", Range(0, 0.6)) = 0.14

        [Header(Light around the stone)]
        [NoScaleOffset] _Environment ("Environment", Cube) = "grey" {}
        _EnvironmentIntensity ("Intensity", Range(0, 5)) = 1
        _EnvironmentRotation ("Rotation", Range(0, 360)) = 0
        _BackgroundDistance ("Background Distance (world units)", Range(0.01, 5)) = 0.3

        // Set by GemInterior.
        [HideInInspector] [NoScaleOffset] _GemInterior ("", Cube) = "black" {}
        [HideInInspector] _GemInteriorCentre ("", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        // In the transparent queue to have the picture of everything opaque behind it.
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "GemForward"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Cull Back
            ZWrite On
            Blend One Zero

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex GemVertex
            #pragma fragment GemFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "GemForwardPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            Cull Back
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "GemShadowPass.hlsl"
            ENDHLSL
        }

        // Drawn by GemInterior, never by the pipeline: the walls of the stone as seen from its centre.
        Pass
        {
            Name "GemInterior"
            Tags { "LightMode" = "GemInterior" }

            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex InteriorVertex
            #pragma fragment InteriorFragment

            #include "GemInteriorPass.hlsl"
            ENDHLSL
        }
    }

    FallBack Off
}
