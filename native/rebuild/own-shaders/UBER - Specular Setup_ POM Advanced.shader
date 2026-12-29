// The port's own shader (not derived from the game or any add-on): the bug body, eyebrows and antennae. A specular
// surface with parallax occlusion mapping (ray march through a height field) and a soft rim on the fur.
Shader "UBER - Specular Setup/ POM Advanced"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _ParallaxMap ("Height Map (G)", 2D) = "white" {}
        _Parallax ("Height Scale", Range(0,0.2)) = 0.03
        _OcclusionMap ("Occlusion (G)", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0,1)) = 1
        _SpecColor ("Specular", Color) = (0,0,0,0)
        _Glossiness ("Smoothness", Range(0,1)) = 0
        _DiffuseScatter ("Rim Amount", Float) = 1
        _DiffuseScatteringColor ("Rim Color", Color) = (1,0.6,0.6,1)
        _DiffuseScatteringExponent ("Rim Exponent", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf StandardSpecular fullforwardshadows addshadow
        #pragma target 3.0

        sampler2D _MainTex, _BumpMap, _ParallaxMap, _OcclusionMap;
        half4 _Color, _DiffuseScatteringColor;
        half _BumpScale, _Parallax, _OcclusionStrength, _Glossiness, _DiffuseScatter, _DiffuseScatteringExponent;

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;   // tangent space
        };

        float2 March(float2 uv, float3 v)
        {
            float steps = lerp(32, 10, saturate(v.z));
            float layer = 1 / steps;
            float2 step = v.xy / max(v.z, 0.25) * _Parallax * layer;
            float2 dx = ddx(uv), dy = ddy(uv);
            float depth = 0;
            float surface = 1 - tex2Dgrad(_ParallaxMap, uv, dx, dy).g;
            float previous = surface;
            [loop] for (int i = 0; i < 32 && depth < surface; i++)
            {
                previous = surface - depth;
                uv -= step;
                depth += layer;
                surface = 1 - tex2Dgrad(_ParallaxMap, uv, dx, dy).g;
            }
            float after = surface - depth;                         // <= 0 at the hit
            float t = saturate(after / (after - previous - 1e-5)); // interpolate between the last two samples
            return uv + step * t;
        }

        void surf(Input IN, inout SurfaceOutputStandardSpecular o)
        {
            float3 v = normalize(IN.viewDir);
            float2 uv = March(IN.uv_MainTex, v);
            half height = tex2D(_ParallaxMap, uv).g;
            // ragged outline: near the silhouette only the tall parts of the height field stay
            clip(height - 0.95 * (1 - saturate(v.z * 2)));
            half4 base = tex2D(_MainTex, uv) * _Color;
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, uv), _BumpScale);
            half rim = pow(1 - saturate(dot(v, o.Normal)), _DiffuseScatteringExponent);
            // the tips of the fur catch light, more so towards the rim
            half tips = height * height * (0.16 + 0.3 * rim) * _DiffuseScatter * _DiffuseScatteringColor.a;
            o.Albedo = base.rgb + _DiffuseScatteringColor.rgb * tips;
            o.Occlusion = lerp(1, tex2D(_OcclusionMap, uv).g, _OcclusionStrength);
            o.Specular = _SpecColor.rgb;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
