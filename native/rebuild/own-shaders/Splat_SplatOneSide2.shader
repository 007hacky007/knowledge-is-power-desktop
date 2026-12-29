// The port's own shader (not derived from the game or any add-on): paint colour. The paint texture's alpha is 1 where clean.
Shader "Splat/SplatOneSide2"
{
    Properties
    {
        _Dec ("Decal", 2D) = "gray" {}
        _Color ("Main Color", Color) = (1,1,1,0.5)
        _DeepAngle ("Deep Angle", Range(0,1)) = 0.5
        _ColorMask ("Colour Mask", Float) = 15
    }
    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            ColorMask [_ColorMask]
            // colour is laid over, alpha is taken away
            BlendOp Add, RevSub
            Blend SrcAlpha OneMinusSrcAlpha, One One

            CGPROGRAM
            #pragma vertex SplatVert
            #pragma fragment frag
            #include "Assets/Port/Shaders/Kip/KipOwnSplat.cginc"

            half4 frag(SplatVaryings i) : SV_Target
            {
                float2 uv;
                half4 d = SplatDecal(i, uv) * _Color;
                clip(d.a - 0.001);
                return d;
            }
            ENDCG
        }
    }
}
