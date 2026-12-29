// The port's own shader (not derived from the game or any add-on): solid black that projectors skip.
Shader "Hidden/iRobi/Ignore Projectors"
{
    Properties { _MainTex ("Main", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "IgnoreProjector"="True" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 vert(float4 v : POSITION) : SV_POSITION { return UnityObjectToClipPos(v); }
            half4 frag() : SV_Target { return half4(0, 0, 0, 1); }
            ENDCG
        }
    }
}
