// Port's own minimal edge-directed smoothing for Antialiasing.cs.
Shader "Hidden/FXAA III (Console)" {
	Properties { _MainTex ("-", 2D) = "" {} }
	SubShader {
		ZTest Always Cull Off ZWrite Off
		Pass {
			CGPROGRAM
			#pragma vertex vert_img
			#pragma fragment frag
			#include "UnityCG.cginc"

			sampler2D _MainTex;
			float4 _MainTex_TexelSize;

			float Luma (float2 uv) { return Luminance(tex2D(_MainTex, uv).rgb); }

			half4 frag (v2f_img i) : SV_Target
			{
				float2 t = _MainTex_TexelSize.xy;
				float a = Luma(i.uv - t), b = Luma(i.uv + float2(t.x, -t.y));
				float c = Luma(i.uv + float2(-t.x, t.y)), d = Luma(i.uv + t);
				float m = Luma(i.uv);
				float lo = min(m, min(min(a, b), min(c, d)));
				float hi = max(m, max(max(a, b), max(c, d)));
				half4 src = tex2D(_MainTex, i.uv);
				if (hi - lo < max(0.05, hi * 0.2)) return src;
				// blur along the edge, across the luma gradient
				float2 dir = float2((c + d) - (a + b), (a + c) - (b + d));
				dir = clamp(dir / (min(abs(dir.x), abs(dir.y)) + 0.05), -4, 4) * t;
				half4 soft = 0.5 * (tex2D(_MainTex, i.uv - dir / 6) + tex2D(_MainTex, i.uv + dir / 6));
				return half4(soft.rgb, src.a);
			}
			ENDCG
		}
	}
	Fallback Off
}
