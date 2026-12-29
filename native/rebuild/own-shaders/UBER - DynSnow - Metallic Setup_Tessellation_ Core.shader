// The port's own shader (not derived from the game or any add-on): snow covered ice (the Snowball material; no tessellation, it has no height map).
Shader "UBER - DynSnow - Metallic Setup/Tessellation/ Core"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Glossiness ("Smoothness", Range(0,1)) = 0.7
        _Metallic ("Metallic", Range(0,1)) = 0
        _Snow ("Snow", Range(0,1)) = 1
        _SnowColorAndCoverage ("Snow Color (A coverage)", Color) = (1,1,1,0.4)
        _SnowSpecGloss ("Snow Specular (A smoothness)", Color) = (0.1,0.1,0.1,0.15)
        _SparkleMapSnow ("Snow Grain", 2D) = "gray" {}
        _SnowMicroTiling ("Grain Tiling", Float) = 4
        _SnowBumpMicro ("Grain Bump", Float) = 0.08
        _Frost ("Frost", Range(0,1)) = 0.9
        _GlitterColor ("Sparkle Color", Color) = (0.8,0.8,0.8,0.2)
        _GlitterDensity ("Sparkle Amount", Range(0,1)) = 0.8
        _GlitterAnimationFrequency ("Sparkle Drift", Float) = 0.02
        _DiffuseScatteringColor ("Scattering Color", Color) = (0.5,0.43,0.43,0)
        _DiffuseScatteringExponent ("Scattering Exponent", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf KipOwnSnow fullforwardshadows addshadow
        #pragma target 3.0
        #include "Assets/Port/Shaders/Kip/KipOwnSnow.cginc"
        ENDCG
    }
    Fallback "Diffuse"
}
