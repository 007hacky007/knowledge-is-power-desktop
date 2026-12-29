// The port's own hair shading (not derived from the game or any add-on): wrapped diffuse and two shifted
// Kajiya-Kay highlights, after the public descriptions by Kajiya and Kay (1989) and Scheuermann (ATI, 2004).
#ifndef KIP_OWN_HAIR_INCLUDED
#define KIP_OWN_HAIR_INCLUDED

#include "UnityPBSLighting.cginc"

sampler2D _MainTex, _NormalTex, _SpecularTex, _ColorMaskTex;
half4 _Color, _SpecularColor, _SpecularColor2, _RimColor, _ColorR, _ColorG, _ColorB, _ColorA;
half _SpecularMultiplier, _SpecularMultiplier2, _PrimaryShift, _SecondaryShift;
half _RimMultiplier, _RimStrength, _BlendAlphaCut;
float4 _MainTex_TexelSize;

struct Input
{
    float2 uv_MainTex;
    float3 viewDir;       // tangent space
    float3 strand;        // world space direction along the hair (the mesh bitangent: strands run along V)
    float facing : VFACE;
};

struct SurfaceOutputKipHair
{
    fixed3 Albedo;
    float3 Normal;
    half3 Emission;
    fixed Alpha;
    float3 Strand;
    half Shift;
    half Grain;
    half Gloss;
};

void vert(inout appdata_full v, out Input o)
{
    UNITY_INITIALIZE_OUTPUT(Input, o);
    float3 n = UnityObjectToWorldNormal(v.normal);
    float3 t = UnityObjectToWorldDir(v.tangent.xyz);
    o.strand = cross(n, t) * v.tangent.w * unity_WorldTransformParams.w;
}

void surf(Input IN, inout SurfaceOutputKipHair o)
{
    float2 uv = IN.uv_MainTex;
    half4 c = tex2D(_MainTex, uv);
#ifdef ANISO_COLORIZER_ON
    half4 mask = tex2D(_ColorMaskTex, uv);
    c.rgb *= lerp(1, _ColorR.rgb, mask.r);
    c.rgb *= lerp(1, _ColorG.rgb, mask.g);
    c.rgb *= lerp(1, _ColorB.rgb, mask.b);
    c.rgb *= lerp(1, _ColorA.rgb, mask.a);
#endif
    c *= _Color;
    // thin strands would vanish in the smaller mips, so alpha is raised with distance
    float2 texel = uv * _MainTex_TexelSize.zw;
    float mip = 0.5 * log2(max(1, max(dot(ddx(texel), ddx(texel)), dot(ddy(texel), ddy(texel)))));
    c.a = saturate(c.a * (1 + 0.3 * mip));
    half3 spec = tex2D(_SpecularTex, uv).rgb;     // R strength, G shift, B noise
    o.Albedo = c.rgb;
    o.Alpha = c.a;
    o.Normal = UnpackNormal(tex2D(_NormalTex, uv));
    half rim = pow(1 - saturate(dot(normalize(IN.viewDir), o.Normal)), max(_RimMultiplier, 0.01));
    o.Emission = _RimColor.rgb * (rim * _RimStrength) * c.rgb;
    o.Normal.z *= IN.facing > 0 ? 1 : -1;
    o.Strand = normalize(IN.strand);
    o.Shift = spec.g - 0.5;
    o.Grain = spec.b;
    o.Gloss = spec.r;
}

half Strand(float3 strand, float3 normal, float3 h, half shift, half exponent)
{
    float3 t = normalize(strand + normal * shift);
    float th = dot(t, h);
    half s = sqrt(saturate(1 - th * th));
    return smoothstep(-1, 0, th) * pow(s, max(exponent, 1));
}

half4 LightingKipOwnHair(SurfaceOutputKipHair s, float3 viewDir, UnityGI gi)
{
    float3 l = gi.light.dir;
    float nl = dot(s.Normal, l);
    float3 h = normalize(l + viewDir);
    half diffuse = saturate(lerp(0.25, 1, nl));

    half3 spec = _SpecularColor.rgb * Strand(s.Strand, s.Normal, h, _PrimaryShift - 0.5 + s.Shift, _SpecularMultiplier);
    spec += _SpecularColor2.rgb * s.Albedo * s.Grain *
            Strand(s.Strand, s.Normal, h, _SecondaryShift - 0.5 + s.Shift, _SpecularMultiplier2) * 2;
    spec *= s.Gloss * saturate(nl * 2 + 0.3);

    half4 c;
    c.rgb = (s.Albedo * diffuse + spec) * gi.light.color + s.Albedo * gi.indirect.diffuse;
    c.a = s.Alpha;
    return c;
}

void LightingKipOwnHair_GI(SurfaceOutputKipHair s, UnityGIInput data, inout UnityGI gi)
{
    gi = UnityGlobalIllumination(data, 1, s.Normal);
}

#endif
