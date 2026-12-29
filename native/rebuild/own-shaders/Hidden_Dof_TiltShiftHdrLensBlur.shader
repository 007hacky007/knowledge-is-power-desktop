// Reconstruction (KIP-RECON): Hidden/Dof/TiltShiftHdrLensBlur of the Standard Assets Image Effects. The original
// source is not available, so this follows the C# side (UnityStandardAssets.ImageEffects.TiltShift): _BlurSize and
// _BlurArea, passes 0/2/4 = tilt shift and 1/3/5 = iris at Preview/Normal/High quality, pass 6 merges _Blurred over
// the source (downsample > 0). The blur is a golden-angle disc whose radius follows a screen-space mask.
Shader "Hidden/Dof/TiltShiftHdrLensBlur" {
	Properties {
		_MainTex ("-", 2D) = "" {}
		_Blurred ("-", 2D) = "" {}
	}
	CGINCLUDE
	#include "UnityCG.cginc"
	sampler2D _MainTex;
	sampler2D _Blurred;
	float4 _MainTex_TexelSize;
	float _BlurSize;
	float _BlurArea;
	float _IrisMode;

	struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

	v2f vert (appdata_img v)
	{
		v2f o;
		o.pos = UnityObjectToClipPos(v.vertex);
		o.uv = v.texcoord.xy;
		return o;
	}

	// KIP-RECON: the masks are guessed. Tilt: blur grows with the distance from the horizontal centre band; iris: with the squared
	// distance from the screen centre (centre stays sharp), so a mild blur only reaches the frame edges as in the capture.
	float TiltMask (float2 uv) { float d = abs(uv.y - 0.5) * 2.0; return saturate(d * d * _BlurArea * 0.25); }
	float IrisMask (float2 uv) { float2 c = (uv - 0.5) * 2.0; return saturate(dot(c, c) * 0.5); }

	half4 Blur (float2 uv, float mask, int samples)
	{
		float2 texel = _MainTex_TexelSize.xy;
		float radius = _BlurSize * 0.25 * mask;
		half4 acc = tex2D(_MainTex, uv);
		float wsum = 1.0;
		for (int k = 1; k < samples; k++)
		{
			float r = sqrt((float)k / (float)samples);
			float a = (float)k * 2.39996323;
			float2 o = float2(cos(a), sin(a)) * r * radius * texel;
			acc += tex2D(_MainTex, uv + o);
			wsum += 1.0;
		}
		return acc / wsum;
	}

	half4 fragTilt (v2f i, int samples) : SV_Target { return Blur(i.uv, TiltMask(i.uv), samples); }
	half4 fragIris (v2f i, int samples) : SV_Target { return Blur(i.uv, IrisMask(i.uv), samples); }
	half4 fragTiltPreview (v2f i) : SV_Target { return fragTilt(i, 8); }
	half4 fragIrisPreview (v2f i) : SV_Target { return fragIris(i, 8); }
	half4 fragTiltNormal (v2f i) : SV_Target { return fragTilt(i, 16); }
	half4 fragIrisNormal (v2f i) : SV_Target { return fragIris(i, 16); }
	half4 fragTiltHigh (v2f i) : SV_Target { return fragTilt(i, 32); }
	half4 fragIrisHigh (v2f i) : SV_Target { return fragIris(i, 32); }
	half4 fragMerge (v2f i) : SV_Target
	{
		half4 src = tex2D(_MainTex, i.uv);
		half4 blurred = tex2D(_Blurred, i.uv);
		return lerp(src, blurred, saturate((_IrisMode > 0.5 ? IrisMask(i.uv) : TiltMask(i.uv)) * 4.0));
	}
	ENDCG
	SubShader {
		ZTest Always Cull Off ZWrite Off
		Pass { CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragTiltPreview
			ENDCG }
		Pass { CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragIrisPreview
			ENDCG }
		Pass { CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragTiltNormal
			ENDCG }
		Pass { CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragIrisNormal
			ENDCG }
		Pass { CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragTiltHigh
			ENDCG }
		Pass { CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragIrisHigh
			ENDCG }
		Pass { CGPROGRAM
			#pragma vertex vert
			#pragma fragment fragMerge
			ENDCG }
	}
	Fallback Off
}
