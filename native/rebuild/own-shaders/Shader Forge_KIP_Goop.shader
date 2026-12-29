// Hand-written: Shader Forge/KIP_Goop. Glossy gel in the external colour (internal colour and glitter not reproduced).
Shader "Shader Forge/KIP_Goop" {
	Properties {
		_ColourExternal ("Colour External", Color) = (0,0.427451,0.7725491,1)
		_ColourInternal ("Colour Internal", Color) = (0.01960784,0.3529412,0.3372549,1)
		_Glitter ("Glitter", 2D) = "white" {}
		_GlitterLightRamp ("Glitter Light Ramp", 2D) = "white" {}
	}
	SubShader {
		Tags { "RenderType"="Opaque" }
		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows
		#pragma target 3.0
		#include "Assets/Port/Shaders/Kip/KipSF.cginc"
		sampler2D _Glitter, _GlitterLightRamp; float4 _ColourExternal, _ColourInternal;

		struct Input { float2 uv_Glitter; };
		void surf (Input IN, inout SurfaceOutputStandard o)
		{
			o.Albedo = _ColourExternal.rgb;
			o.Metallic = 0;
			o.Smoothness = 0.85;
			o.Emission = 0;
		}
		ENDCG
	}
	FallBack "Diffuse"
}
