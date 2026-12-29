// Hand-written for the KIP rebuild: shared helpers of the game's own "Shader Forge/KIP_*" shaders (built-in pipeline).
// The originals are Shader Forge PBR graphs (R_M_AO packed map: R roughness, G metallic, B occlusion).
#ifndef KIP_SF_INCLUDED
#define KIP_SF_INCLUDED
#include "UnityCG.cginc"

// Room colours set by ScenarioColouriser / SetRoomColours (Shader.SetGlobalColor, already linear).
// (KIP_Background declares them itself; a Properties entry would hide the global.)

// KIP-COMPAT: stand-in for the Enlighten realtime GI (bounce light) that the export no longer carries (data-audit 9). Albedo-proportional
// fill, a per-scene global set by Port/PortLightCompat (-kipFill Scene=value); 0 = off.
float _KipGIFill;
float _KipGIFillMul; // per material (Properties entry, default 1), set from the PortLightCompat material table
#define KIP_GI_FILL(o) ((o).Albedo * (_KipGIFill * _KipGIFillMul))

// tolerant tangent normal decode (BC5 RG, DXT5nm AG, plain RGBA all give X = min(R, A))
inline half3 Kip_Normal(half4 t, half strength)
{
    half3 n;
    n.x = (min(t.r, t.a) * 2.0h - 1.0h) * strength;
    n.y = (t.g * 2.0h - 1.0h) * strength;
    n.z = sqrt(saturate(1.0h - dot(n.xy, n.xy)));
    return n;
}

inline half3 Kip_BlendNormal(half3 a, half3 b)
{
    return normalize(half3(a.xy + b.xy, a.z * b.z));
}

// KIP_Background tint selection: 1 = background, 2 = primary, 3 = secondary (fractions lerp).
inline float3 Kip_SelectTint(float sel, float3 bg, float3 pri, float3 sec)
{
    return sel < 2.0 ? lerp(bg, pri, saturate(sel - 1.0)) : lerp(pri, sec, saturate(sel - 2.0));
}
#endif
