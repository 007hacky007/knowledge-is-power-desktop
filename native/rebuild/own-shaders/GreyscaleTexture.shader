// Hand-written: GreyscaleTexture. UI sprite with optional greyscale (UGUI stencil (Mask) and colour mask honoured: the pip portrait is clipped to a circle by the Mask sprite).
Shader "GreyscaleTexture" {
	Properties {
		[Toggle] _GreyScale ("Toggle GreyScale", Float) = 0
		[PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
		_StencilComp ("Stencil Comparison", Float) = 8
		_Stencil ("Stencil ID", Float) = 0
		_StencilOp ("Stencil Operation", Float) = 0
		_StencilWriteMask ("Stencil Write Mask", Float) = 255
		_StencilReadMask ("Stencil Read Mask", Float) = 255
		_ColorMask ("Color Mask", Float) = 15
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent" "CanUseSpriteAtlas"="True" }
		Pass {
			Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
			ColorMask [_ColorMask]
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Off
			ZTest Always

			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			sampler2D _MainTex; float4 _MainTex_ST; float _GreyScale;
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
				fixed4 c = tex2D(_MainTex, TRANSFORM_TEX(i.uv, _MainTex)) * i.col; if (_GreyScale > 0.5) c.rgb = dot(c.rgb, fixed3(0.299, 0.587, 0.114)); return c;
			}
			ENDCG
		}
	}
}
