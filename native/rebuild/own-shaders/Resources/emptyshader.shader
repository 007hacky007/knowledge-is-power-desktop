// The port's own shader (not derived from the game or any add-on): draws nothing. It marks a renderer that projectors must still reach.
Shader "iRobi/Empty-Shader"
{
    SubShader
    {
        Pass
        {
            ColorMask 0
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert() : SV_POSITION { return float4(0, 0, 0, 1); }
            half4 frag() : SV_Target { return 0; }
            ENDCG
        }
    }
}
