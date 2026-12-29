// The port's own shader (not derived from the game or any add-on): tinted texture over everything, red channel as the mask.
Shader "Unlit/MaskedNoZ"
{
    Properties
    {
        _MainTex ("Base (RGB)", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            half4 _Tint;
            half4 frag(v2f_img i) : SV_Target
            {
                half4 t = tex2D(_MainTex, TRANSFORM_TEX(i.uv, _MainTex));
                return half4(t.rgb * _Tint.rgb, t.r * _Tint.a);
            }
            ENDCG
        }
    }
}
