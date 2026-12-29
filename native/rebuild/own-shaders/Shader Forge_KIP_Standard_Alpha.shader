// Hand-written: Shader Forge/KIP_Standard_Alpha. Alpha blended variant.
Shader "Shader Forge/KIP_Standard_Alpha" {
	Properties {
		_Tint ("Tint", Color) = (1,1,1,1)
		_MainTex ("Albedo MAP", 2D) = "white" {}
		_R_M_AOMAP ("R_M_AO MAP", 2D) = "white" {}
		[MaterialToggle] _Metalliconslider ("Metallic on slider", Float) = 0
		_Metallic ("Metallic", Range(0, 1)) = 0
		[MaterialToggle] _Roughnessonslider ("Roughness on slider", Float) = 1
		_Roughness ("Roughness", Range(0, 1)) = 0
		_BumpMap ("Normal Map", 2D) = "bump" {}
		_NormalBlend ("Normal Blend", Range(0, 1)) = 0
		_DetailNormal ("Detail Normal", 2D) = "bump" {}
		_AOLevel ("AO Level", Range(0, 1)) = 1
		_EmissionMap ("Emission Map", 2D) = "black" {}
		_EmissionLevel ("Emission Level", Float) = 0
		[HideInInspector] _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5
	}
	SubShader {
		Tags { "RenderType"="Transparent" "Queue"="Transparent" }
		LOD 300
		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows alpha:fade
		#pragma target 3.0
		#include "Assets/Port/Shaders/Kip/KipSF.cginc"
		sampler2D _MainTex, _BumpMap, _R_M_AOMAP, _DetailNormal, _EmissionMap;
		float4 _Tint;
		float _Metalliconslider, _Metallic, _Roughnessonslider, _Roughness, _NormalBlend, _AOLevel, _EmissionLevel;
		struct Input { float2 uv_MainTex; float2 uv_BumpMap; float2 uv_DetailNormal; };
		void surf (Input IN, inout SurfaceOutputStandard o)
		{
			half4 rma = tex2D(_R_M_AOMAP, IN.uv_MainTex);
			half4 c = tex2D(_MainTex, IN.uv_MainTex);
			o.Albedo = c.rgb * _Tint.rgb;
			o.Alpha = c.a * _Tint.a;
			half3 n = Kip_Normal(tex2D(_BumpMap, IN.uv_BumpMap), 1);
			o.Normal = lerp(n, Kip_BlendNormal(n, Kip_Normal(tex2D(_DetailNormal, IN.uv_DetailNormal), 1)), _NormalBlend);
			o.Metallic = _Metalliconslider > 0.5 ? _Metallic : rma.g;
			o.Smoothness = 1 - (_Roughnessonslider > 0.5 ? _Roughness : rma.r);
			o.Occlusion = lerp(1, rma.b, _AOLevel);
			o.Emission = tex2D(_EmissionMap, IN.uv_MainTex).rgb * _EmissionLevel;
		}
		ENDCG
	}
	FallBack "Diffuse"
}
