// Hand-written: Unlit/TransparentNoZ. Alpha blended, ignores depth.
Shader "Unlit/TransparentNoZ" {
	Properties {
		_MainTex ("Base (RGB) Trans (A)", 2D) = "white" {}
		_Tint ("Tint", Color) = (1,1,1,1)
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Overlay" }
		Pass {
			ZTest Always
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Off

			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			sampler2D _MainTex; float4 _MainTex_ST; float4 _Tint;
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; float3 wpos : TEXCOORD1; float3 nrm : TEXCOORD2; };
			v2f vert (appdata_full v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = v.texcoord.xy;
				o.col = v.color;
				o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
				o.nrm = UnityObjectToWorldNormal(v.normal);
				return o;
			}
			fixed4 frag (v2f i) : SV_Target
			{
				return tex2D(_MainTex, TRANSFORM_TEX(i.uv, _MainTex)) * _Tint;
			}
			ENDCG
		}
	}
}
