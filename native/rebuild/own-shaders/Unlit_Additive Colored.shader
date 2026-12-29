// The port's own shader (not derived from the game or any add-on): additive sprite tinted by vertex colour.
Shader "Unlit/Additive Colored"
{
    Properties { _MainTex ("Base (RGB), Alpha (A)", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = saturate(v.color);
                return o;
            }
            half4 frag(v2f i) : SV_Target
            {
                half4 t = tex2D(_MainTex, i.uv);
                clip(t.a * i.color.a - 0.01);
                return half4(t.rgb * i.color.rgb, 1);
            }
            ENDCG
        }
    }
}
