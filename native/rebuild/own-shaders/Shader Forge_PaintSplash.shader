// Hand-written: Shader Forge/PaintSplash. Paint splash cut by the splash texture.
Shader "Shader Forge/PaintSplash" {
	Properties {
		_Color ("Color", Color) = (0.07843138,0.3921569,0.7843137,1)
		_Cutout ("Cutout", Range(0, 1)) = 1
		_DistortTexture ("DistortTexture", 2D) = "bump" {}
		_Splash ("Splash", 2D) = "white" {}
		_Noise ("Noise", 2D) = "white" {}
		_Normal ("Normal", 2D) = "bump" {}
		_node_9939 ("node_9939", Float) = 1
		[HideInInspector] _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
	}
	SubShader {
		Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows
		#pragma target 3.0
		#include "Assets/Port/Shaders/Kip/KipSF.cginc"
		sampler2D _Splash, _Normal; float4 _Color; float _Cutout;
		struct Input { float2 uv_Splash; };
		void surf (Input IN, inout SurfaceOutputStandard o)
		{
			float a = tex2D(_Splash, IN.uv_Splash).r;
			clip(a - (1 - _Cutout) * 0.9);
			o.Albedo = _Color.rgb; o.Smoothness = 0.8; o.Normal = Kip_Normal(tex2D(_Normal, IN.uv_Splash), 1);
		}
		ENDCG
	}
	FallBack "Diffuse"
}
