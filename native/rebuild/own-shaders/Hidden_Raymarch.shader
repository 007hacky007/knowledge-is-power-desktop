// Port's own shader for LightShafts.cs: marches the view ray through the light's square frustum, additive.
Shader "Hidden/Raymarch" {
	SubShader {
		Tags { "Queue" = "Transparent" "RenderType" = "ShaftVolume" "IgnoreProjector" = "True" }
		Pass {
			Blend One One
			Cull Front
			ZTest Always
			ZWrite Off
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma target 3.0
			#include "UnityCG.cginc"

			UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
			UNITY_DECLARE_DEPTH_TEXTURE(_ShaftDepth); // seen from the light
			sampler2D _Curve;
			float4 _ShaftColor;
			float4 _Frustum; // near, far, tan of the half angle, extinction

			struct v2f { float4 pos : SV_POSITION; float3 local : TEXCOORD0; float4 screen : TEXCOORD1; };

			v2f vert (float4 vertex : POSITION)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(vertex);
				o.local = vertex.xyz;
				o.screen = ComputeScreenPos(o.pos);
				return o;
			}

			// keeps the part of [t0,t1] where d0 + t * d1 >= 0
			void Clip (float d0, float d1, inout float t0, inout float t1)
			{
				if (abs(d1) < 1e-6) { if (d0 < 0) t1 = -1; return; }
				float t = -d0 / d1;
				if (d1 > 0) t0 = max(t0, t); else t1 = min(t1, t);
			}

			// 1 unless something is between the light and p (object space = the light's view space, z forward)
			float Lit (float3 p)
			{
				float n = _Frustum.x, f = _Frustum.y;
				float2 uv = p.xy / (p.z * _Frustum.z) * 0.5 + 0.5; // render textures sample bottom up in Unity
				float d = SAMPLE_DEPTH_TEXTURE_LOD(_ShaftDepth, float4(uv, 0, 0));
				#if defined(UNITY_REVERSED_Z)
				d = 1 - d;
				#endif
				float blocker = n * f / (f - d * (f - n));
				return p.z <= blocker + 0.02 ? 1 : 0;
			}

			float4 frag (v2f i) : SV_Target
			{
				// the matrix has no scale, so object space distances are world distances
				float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
				float3 dir = normalize(i.local - eye);
				float3 forward = mul((float3x3)unity_CameraToWorld, float3(0, 0, 1));
				float along = dot(normalize(mul((float3x3)unity_ObjectToWorld, dir)), forward);
				float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));

				float n = _Frustum.x, f = _Frustum.y, k = _Frustum.z;
				float t0 = 0, t1 = scene / max(along, 1e-4);
				Clip(eye.z - n, dir.z, t0, t1);
				Clip(f - eye.z, -dir.z, t0, t1);
				Clip(k * eye.z - eye.x, k * dir.z - dir.x, t0, t1);
				Clip(k * eye.z + eye.x, k * dir.z + dir.x, t0, t1);
				Clip(k * eye.z - eye.y, k * dir.z - dir.y, t0, t1);
				Clip(k * eye.z + eye.y, k * dir.z + dir.y, t0, t1);
				if (t1 <= t0) return 0;

				// lengths are measured in the volume's own units (width, height and depth are 1), which is what the
				// brightness and extinction values of the scenes are sized for
				float3 size = float3(2 * f * k, 2 * f * k, f - n);
				float unit = length(dir / size);
				const int steps = 32;
				float dt = (t1 - t0) / steps;
				float sum = 0;
				float jitter = frac(52.98 * frac(dot(i.pos.xy, float2(0.0671, 0.0058)))); // turns shadow banding into fine grain
				for (int s = 0; s < steps; s++)
				{
					float t = t0 + (s + jitter) * dt;
					float3 p = eye + dir * t;
					sum += Lit(p) * tex2Dlod(_Curve, float4(saturate(p.z / f), 0.5, 0, 0)).r * exp(-_Frustum.w * (t - t0) * unit);
				}
				return float4(_ShaftColor.rgb * (sum * dt * unit), 0);
			}
			ENDCG
		}
	}
	// the light's camera draws the scene with this one, picked by RenderType: only solid things block, from both sides
	// (the stage floor and the pedestal only face away from the light)
	SubShader {
		Tags { "RenderType" = "Opaque" }
		Pass {
			Cull Off
			ColorMask 0
			ZWrite On
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			float4 vert (float4 vertex : POSITION) : SV_POSITION { return UnityObjectToClipPos(vertex); }
			float4 frag () : SV_Target { return 0; }
			ENDCG
		}
	}
	Fallback Off
}
