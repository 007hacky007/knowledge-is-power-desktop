// The port's own shader (not derived from the game or any add-on): two sided see-through hair and trimmings. The
// solid core is drawn first with depth, then the soft edges are blended without writing depth.
Shader "Advanced Hair Shader Pack/Aniso Scheuermann Uber Double Sided"
{
    Properties
    {
        _MainTex ("Diffuse (RGB) Alpha (A)", 2D) = "white" {}
        _Color ("Main Color", Color) = (1,1,1,1)
        _NormalTex ("Normal Map", 2D) = "bump" {}
        _SpecularTex ("Specular (R) Shift (G) Noise (B)", 2D) = "gray" {}
        _SpecularMultiplier ("Primary Exponent", Float) = 100
        _SpecularColor ("Primary Color", Color) = (1,1,1,1)
        _SpecularMultiplier2 ("Secondary Exponent", Float) = 10
        _SpecularColor2 ("Secondary Color", Color) = (1,1,1,1)
        _PrimaryShift ("Primary Shift", Float) = 0.5
        _SecondaryShift ("Secondary Shift", Float) = 0.7
        _Cutoff ("Alpha Cutoff", Float) = 0.5
        _BlendAlphaCut ("Blended Area Alpha Cutoff", Float) = 0
        _RimMultiplier ("Rim Exponent", Float) = 2
        _RimStrength ("Rim Strength", Float) = 0
        _RimColor ("Rim Color", Color) = (1,1,1,1)
        _ColorMaskTex ("Color Mask (RGBA)", 2D) = "black" {}
        _ColorR ("Tint R", Color) = (1,1,1,1)
        _ColorG ("Tint G", Color) = (1,1,1,1)
        _ColorB ("Tint B", Color) = (1,1,1,1)
        _ColorA ("Tint A", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off

        // solid core
        ZWrite On
        CGPROGRAM
        #pragma surface surf KipOwnHair vertex:vert alphatest:_Cutoff addshadow
        #pragma shader_feature ANISO_COLORIZER_ON
        #pragma target 3.0
        #include "Assets/Port/Shaders/Kip/KipOwnHair.cginc"
        ENDCG

        // soft edges
        ZWrite Off
        ZTest Less
        CGPROGRAM
        #pragma surface surf KipOwnHair vertex:vert alpha:fade finalcolor:EdgeOnly
        #pragma shader_feature ANISO_COLORIZER_ON
        #pragma target 3.0
        #include "Assets/Port/Shaders/Kip/KipOwnHair.cginc"

        void EdgeOnly(Input IN, SurfaceOutputKipHair o, inout fixed4 color)
        {
            clip(o.Alpha - max(_BlendAlphaCut, 0.004));
        }
        ENDCG
    }
    Fallback "Legacy Shaders/Transparent/Cutout/VertexLit"
}
