// The port's own snow and ice surface (not derived from the game or any add-on): a Standard surface with a snow
// layer on upward faces, a frost rim and view-dependent sparkle. Shared by both snow materials' shaders.
#ifndef KIP_OWN_SNOW_INCLUDED
#define KIP_OWN_SNOW_INCLUDED

#include "UnityPBSLighting.cginc"

sampler2D _MainTex, _BumpMap, _SparkleMapSnow;
half4 _Color, _SnowColorAndCoverage, _SnowSpecGloss, _GlitterColor, _DiffuseScatteringColor;
half _BumpScale, _Glossiness, _Metallic, _Snow, _SnowBumpMicro, _Frost;
half _SnowMicroTiling, _GlitterDensity, _DiffuseScatteringExponent, _GlitterAnimationFrequency;

struct Input
{
    float2 uv_MainTex;
    float3 viewDir;
    float3 worldNormal;
    INTERNAL_DATA
};

struct SurfaceOutputKipSnow
{
    fixed3 Albedo;
    float3 Normal;
    half3 Emission;
    half Metallic;
    half Smoothness;
    half Occlusion;
    fixed Alpha;
    half3 Facet;     // world space sparkle facet tilt
    half Sparkle;    // sparkle amount at this pixel
};

void surf(Input IN, inout SurfaceOutputKipSnow o)
{
    float2 uv = IN.uv_MainTex;
    half4 base = tex2D(_MainTex, uv) * _Color;
    float2 microUV = uv * _SnowMicroTiling;
    half4 grain = tex2D(_SparkleMapSnow, microUV);
    half4 patch = tex2D(_SparkleMapSnow, uv * 1.3 + 0.37);

    half3 normal = UnpackScaleNormal(tex2D(_BumpMap, uv), _BumpScale);
    float3 up = WorldNormalVector(IN, normal);

    // snow settles on faces that look up; the noise breaks the edge, coverage comes from the material
    half amount = _Snow * _SnowColorAndCoverage.a;
    half cover = saturate((up.y * 0.6 + (patch.g - 0.45) * 0.9 + amount - 0.55) * 2.5);

    half facing = saturate(dot(normalize(IN.viewDir), normal));
    half frost = _Frost * saturate(pow(1 - facing, 2) + (grain.g - 0.5) * 0.3);

    half3 bumpy = normal;
    bumpy.xy += (grain.rg - 0.5) * _SnowBumpMicro * 4 * cover;
    o.Normal = normalize(bumpy);

    half white = max(cover, frost * 0.6);
    o.Albedo = lerp(base.rgb, _SnowColorAndCoverage.rgb * (0.85 + 0.15 * grain.g), white);
    o.Metallic = _Metallic;
    o.Smoothness = lerp(_Glossiness, _SnowSpecGloss.a * 2, cover);
    o.Occlusion = 1;
    o.Alpha = 1;

    // light scattered inside the ice shows at grazing angles
    half rim = pow(1 - facing, _DiffuseScatteringExponent * 0.5);
    o.Emission = _DiffuseScatteringColor.rgb * o.Albedo * rim * 0.35;

    float2 drift = IN.viewDir.xy * 0.02 + _Time.y * _GlitterAnimationFrequency * 0.1;
    half3 tilt = tex2D(_SparkleMapSnow, microUV * 2 + drift).rgb * 2 - 1;
    o.Facet = WorldNormalVector(IN, normalize(normal + tilt * 0.9));
    o.Sparkle = _GlitterDensity * saturate(white + 0.35);
}

half4 LightingKipOwnSnow(SurfaceOutputKipSnow s, float3 viewDir, UnityGI gi)
{
    SurfaceOutputStandard std = (SurfaceOutputStandard)0;
    std.Albedo = s.Albedo;
    std.Normal = s.Normal;
    std.Metallic = s.Metallic;
    std.Smoothness = s.Smoothness;
    std.Occlusion = s.Occlusion;
    std.Alpha = s.Alpha;
    half4 c = LightingStandard(std, viewDir, gi);

    half3 h = normalize(gi.light.dir + viewDir);
    half glint = pow(saturate(dot(normalize(s.Facet), h)), 160);
    c.rgb += gi.light.color * _GlitterColor.rgb * (glint * s.Sparkle * 3);
    return c;
}

void LightingKipOwnSnow_GI(SurfaceOutputKipSnow s, UnityGIInput data, inout UnityGI gi)
{
    Unity_GlossyEnvironmentData env = UnityGlossyEnvironmentSetup(s.Smoothness, data.worldViewDir, s.Normal,
        lerp(unity_ColorSpaceDielectricSpec.rgb, s.Albedo, s.Metallic));
    gi = UnityGlobalIllumination(data, s.Occlusion, s.Normal, env);
}

#endif
