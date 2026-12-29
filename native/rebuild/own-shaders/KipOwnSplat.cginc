// The port's own code (not derived from any add-on): stamps a decal into a mesh's paint texture. The posed mesh is drawn
// laid out by its second UV set (the view is the unit square), while the decal is looked up by each point's place in the world.
#ifndef KIP_OWN_SPLAT_INCLUDED
#define KIP_OWN_SPLAT_INCLUDED

#include "UnityCG.cginc"

sampler2D _Dec;
float4x4 _KipDecal;     // world to the decal's box, -0.5 to 0.5 on each axis
float4 _KipForward;     // the direction the decal is thrown
half4 _Color;
half _DeepAngle;

struct SplatVaryings
{
    float4 pos : SV_POSITION;
    float3 decal : TEXCOORD0;
    float2 uv : TEXCOORD1;
    float facing : TEXCOORD2;  // cosine between the surface and the direction back along the throw
};

SplatVaryings SplatVert(float4 vertex : POSITION, float3 normal : NORMAL, float2 uv2 : TEXCOORD1)
{
    SplatVaryings o;
    o.uv = frac(uv2);
    o.pos = mul(UNITY_MATRIX_VP, float4(o.uv, 0, 1));
    o.decal = mul(_KipDecal, mul(unity_ObjectToWorld, vertex)).xyz;
    o.facing = dot(UnityObjectToWorldNormal(normal), -_KipForward.xyz);
    return o;
}

// decal sample with alpha faded on surfaces turned away and cut outside the box
half4 SplatDecal(SplatVaryings i, out float2 uv)
{
    uv = i.decal.xy + 0.5;
    half4 d = tex2D(_Dec, uv);
    half inside = all(abs(i.decal) <= 0.5);
    d.a *= inside * saturate(i.facing + _DeepAngle);
    return d;
}
#endif
