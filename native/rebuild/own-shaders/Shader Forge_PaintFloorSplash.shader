// Hand-written: Shader Forge/PaintFloorSplash. Floor splash.
Shader "Shader Forge/PaintFloorSplash" {
	Properties {
		_Color ("Color", Color) = (0.07843138,0.3921569,0.7843137,1)
		_AlphaTexture ("AlphaTexture", 2D) = "white" {}
		_Cutout ("Cutout", Range(0, 1)) = 0
		_Normal ("Normal", 2D) = "bump" {}
		[HideInInspector] _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
	}
	SubShader {
		Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows
		#pragma target 3.0
		#include "Assets/Port/Shaders/Kip/KipSF.cginc"
		sampler2D _AlphaTexture, _Normal; float4 _Color; float _Cutout;
		struct Input { float2 uv_AlphaTexture; };
		void surf (Input IN, inout SurfaceOutputStandard o)
		{
			clip(tex2D(_AlphaTexture, IN.uv_AlphaTexture).r - _Cutout);
			o.Albedo = _Color.rgb; o.Smoothness = 0.8; o.Normal = Kip_Normal(tex2D(_Normal, IN.uv_AlphaTexture), 1);
		}
		ENDCG
	}
	FallBack "Diffuse"
}
