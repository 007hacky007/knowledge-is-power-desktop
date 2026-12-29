// The port's own shader (not derived from the game or any add-on): a plain texture behind everything else.
Shader "iRobi/Unlit"
{
    Properties { _MainTex ("Base (RGB)", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Background" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 frag(v2f_img i) : SV_Target { return tex2D(_MainTex, i.uv); }
            ENDCG
        }
    }
}
