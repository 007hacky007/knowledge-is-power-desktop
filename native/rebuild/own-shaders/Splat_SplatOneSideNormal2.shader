// The port's own shader (not derived from the game or any add-on): paint relief. Blends the decal's normal over a copy of the current one.
Shader "Splat/SplatOneSideNormal2"
{
    Properties
    {
        _Dec ("Decal", 2D) = "gray" {}
        _DecN ("Decal NRM", 2D) = "bump" {}
        _OrigN ("Original NRM", 2D) = "bump" {}
        _DeepAngle ("Deep Angle", Range(0,1)) = 0.5
        _splatBias ("Splat Bias", Range(0,1)) = 0.65
        _splatScale ("Splat Scale", Range(0,1)) = 1
    }
    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always

            CGPROGRAM
            #pragma vertex SplatVert
            #pragma fragment frag
            #include "Assets/Port/Shaders/Kip/KipOwnSplat.cginc"

            sampler2D _DecN, _OrigN;
            half _splatBias, _splatScale;

            half4 frag(SplatVaryings i) : SV_Target
            {
                float2 uv;
                half4 d = SplatDecal(i, uv);
                half k = _splatScale * min(_splatBias, d.a);
                clip(k - 0.001);
                // x is kept in alpha, red stays free for the soot or frost mask
                half4 o = tex2D(_OrigN, i.uv);
                half3 was;
                was.xy = half2(min(o.r, o.a), o.g) * 2 - 1;
                was.z = sqrt(saturate(1 - dot(was.xy, was.xy)));
                half3 n = normalize(lerp(was, UnpackNormal(tex2D(_DecN, uv)), k));
                half3 e = n * 0.5 + 0.5;
                return half4(1, e.y, e.y, e.x);
            }
            ENDCG
        }
    }
}
